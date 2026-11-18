using System.Net;
using System.Text;
using System.Text.Json;
using Xunit;

namespace SmartFix.IntegrationTests;

[Collection(ApiCollection.Name)]
public class AuthorizationAndUploadTests
{
    private readonly SmartFixFactory _factory;
    public AuthorizationAndUploadTests(SmartFixFactory factory) => _factory = factory;

    [Fact]
    public async Task Customers_cannot_read_or_cancel_other_customers_requests()
    {
        var alice = await _factory.RegisterCustomerAsync("alice@example.com");
        var bob = await _factory.RegisterCustomerAsync("bob@example.com");
        var requestId = await TestData.CreateRequestAsync(alice);

        Assert.Equal(HttpStatusCode.Forbidden, (await bob.GetAsync($"/api/requests/{requestId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await bob.PostJsonAsync($"/api/requests/{requestId}/cancel", null)).StatusCode);
        var list = await bob.GetJsonAsync<JsonElement>("/api/requests");
        Assert.Equal(0, list.GetProperty("totalCount").GetInt32());

        var detail = await alice.GetJsonAsync<JsonElement>($"/api/requests/{requestId}");
        var imageUrl = detail.GetProperty("images").EnumerateArray().First().GetProperty("url").GetString()!;
        Assert.Equal(HttpStatusCode.OK, (await alice.GetAsync(imageUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await bob.GetAsync(imageUrl)).StatusCode);
        var anon = await _factory.CreateApiClientAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync(imageUrl)).StatusCode);
    }

    [Fact]
    public async Task Technician_cannot_act_on_bookings_assigned_to_someone_else()
    {
        var customer = await _factory.RegisterCustomerAsync("idor-customer@example.com");
        var (_, techId) = await _factory.FreshTechnicianAsync();
        var requestId = await TestData.CreateRequestAsync(customer);
        var bookingId = await TestData.CreateBookingAsync(customer, requestId, techId);

        var other = await _factory.CreateApiClientAsync();
        var govs = await other.GetJsonAsync<JsonElement>("/api/catalog/governorates");
        var cats = await other.GetJsonAsync<JsonElement>("/api/catalog/categories");
        var register = await other.PostJsonAsync("/api/auth/register/technician", new
        {
            fullName = "Other Tech", nickname = "Othertech", email = "other-tech@example.com", password = "Technician-Pass-12345", phone = "01099998888",
            preferredLanguage = "en", bio = "", yearsOfExperience = 2,
            skillCategoryIds = new[] { cats.EnumerateArray().First().GetProperty("id").GetInt32() },
            areaIds = new[] { (await other.GetJsonAsync<JsonElement>($"/api/catalog/governorates/{govs.EnumerateArray().First().GetProperty("id").GetInt32()}/areas")).EnumerateArray().First().GetProperty("id").GetInt32() }
        });
        await register.ShouldBeAsync(201);

        Assert.Equal(HttpStatusCode.Forbidden, (await other.PostJsonAsync($"/api/bookings/{bookingId}/accept", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync($"/api/bookings/{bookingId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync($"/api/bookings/{bookingId}/messages")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.PostJsonAsync($"/api/bookings/{bookingId}/tracking-consent", new { enabled = true })).StatusCode);
    }

    [Fact]
    public async Task Unverified_technician_is_never_suggested_and_cannot_be_booked()
    {
        var customer = await _factory.RegisterCustomerAsync("unverified-flow@example.com");
        var (serviceId, gov, area) = await TestData.PlumbingInKhususAsync(customer);
        var cats = await customer.GetJsonAsync<JsonElement>("/api/catalog/categories");
        var plumbing = cats.EnumerateArray().First(c => c.GetProperty("slug").GetString() == "plumbing").GetProperty("id").GetInt32();

        var newbie = await _factory.CreateApiClientAsync();
        var register = await newbie.PostJsonAsync("/api/auth/register/technician", new
        {
            fullName = "New Tech", nickname = "Newbie", email = "newbie-tech@example.com", password = "Technician-Pass-12345", phone = "01077776666",
            preferredLanguage = "ar", bio = "", yearsOfExperience = 1, skillCategoryIds = new[] { plumbing }, areaIds = new[] { area }
        });
        await register.ShouldBeAsync(201);
        var newbieId = (await register.JsonAsync()).GetProperty("id").GetInt32();

        var requestId = await TestData.CreateRequestAsync(customer);
        var suggestions = await customer.GetJsonAsync<JsonElement>($"/api/requests/{requestId}/suggestions");
        Assert.DoesNotContain(suggestions.EnumerateArray(), s => s.GetProperty("id").GetInt32() == newbieId);
        var booking = await customer.PostJsonAsync("/api/bookings", new { serviceRequestId = requestId, technicianId = newbieId }, Guid.NewGuid().ToString());
        await booking.ShouldBeAsync(422, "TECHNICIAN_NOT_ELIGIBLE");
    }

    [Fact]
    public async Task Request_upload_validation_rejects_fake_images_and_too_many_files()
    {
        var customer = await _factory.RegisterCustomerAsync("upload-customer@example.com");
        var (serviceId, gov, area) = await TestData.PlumbingInKhususAsync(customer);

        var fake = TestData.RequestForm(serviceId, gov, area, 1, imageBytes: Encoding.ASCII.GetBytes("GIF89a not really"), imageName: "x.jpg");
        await (await customer.PostFormAsync("/api/requests", fake, Guid.NewGuid().ToString())).ShouldBeAsync(422, "FILE_INVALID");

        var tooMany = TestData.RequestForm(serviceId, gov, area, 6);
        await (await customer.PostFormAsync("/api/requests", tooMany, Guid.NewGuid().ToString())).ShouldBeAsync(422, "TOO_MANY_FILES");

        var badExt = TestData.RequestForm(serviceId, gov, area, 1, imageName: "photo.svg");
        await (await customer.PostFormAsync("/api/requests", badExt, Guid.NewGuid().ToString())).ShouldBeAsync(422, "FILE_TYPE_NOT_ALLOWED");

        // FIXED services coerce quantity to 1; a METER service with quantity 0 must be rejected
        var (meterServiceId, _, _) = await TestData.PlumbingInKhususAsync(customer, "Water pipe installation");
        var badQuantity = TestData.RequestForm(meterServiceId, gov, area, 1, quantity: 0);
        var r = await customer.PostFormAsync("/api/requests", badQuantity, Guid.NewGuid().ToString());
        Assert.Contains((int)r.StatusCode, new[] { 400, 422 });
        var fixedWithZero = TestData.RequestForm(serviceId, gov, area, 1, quantity: 0);
        var created = await customer.PostFormAsync("/api/requests", fixedWithZero, Guid.NewGuid().ToString());
        await created.ShouldBeAsync(201);
        Assert.Equal(1m, (await created.JsonAsync()).GetProperty("quantity").GetDecimal());

        // governorate/area mismatch
        var govs = await customer.GetJsonAsync<JsonElement>("/api/catalog/governorates");
        var cairo = govs.EnumerateArray().First(g => g.GetProperty("code").GetString() == "CAI").GetProperty("id").GetInt32();
        var mismatch = TestData.RequestForm(serviceId, cairo, area, 1);
        await (await customer.PostFormAsync("/api/requests", mismatch, Guid.NewGuid().ToString())).ShouldBeAsync(422, "AREA_MISMATCH");
    }

    [Fact]
    public async Task Blocked_customer_is_rejected_on_next_request_and_cannot_login()
    {
        var victim = await _factory.RegisterCustomerAsync("blocked@example.com");
        var me = await victim.GetJsonAsync<JsonElement>("/api/auth/me");
        var admin = await _factory.AdminAsync();
        await (await admin.PostJsonAsync($"/api/admin/customers/{me.GetProperty("id").GetInt32()}/block", new { reason = "Abusive behaviour reported twice." })).ShouldBeAsync(204);

        await Task.Delay(TimeSpan.FromSeconds(5.5)); // account-status cache TTL
        await (await victim.GetAsync("/api/customers/me")).ShouldBeAsync(403, "ACCOUNT_BLOCKED");
        var login = await (await _factory.CreateApiClientAsync()).PostJsonAsync("/api/auth/login", new { email = "blocked@example.com", password = "Customer-Pass-12345", role = "Customer" });
        await login.ShouldBeAsync(403, "ACCOUNT_BLOCKED");
    }

    [Fact]
    public async Task Complaint_requires_active_booking_and_admin_resolution_is_audited()
    {
        var customer = await _factory.RegisterCustomerAsync("complaint-customer@example.com");
        var (technician, techId) = await _factory.FreshTechnicianAsync();
        var admin = await _factory.AdminAsync();
        var requestId = await TestData.CreateRequestAsync(customer);
        var bookingId = await TestData.CreateBookingAsync(customer, requestId, techId);

        MultipartFormDataContent Form() => new()
        {
            { new StringContent(bookingId.ToString()), "bookingId" },
            { new StringContent("Technician was late"), "subject" },
            { new StringContent("The technician arrived two hours after the agreed time without notice."), "description" },
            { TestData.File(TestData.Jpeg(), "image/jpeg"), "evidence", "proof.jpg" }
        };
        await (await customer.PostFormAsync("/api/complaints", Form(), Guid.NewGuid().ToString())).ShouldBeAsync(422, "INVALID_STATE_TRANSITION");

        (await technician.PostJsonAsync($"/api/bookings/{bookingId}/accept", null)).EnsureSuccessStatusCode();
        var created = await customer.PostFormAsync("/api/complaints", Form(), Guid.NewGuid().ToString());
        await created.ShouldBeAsync(201);
        var complaintId = (await created.JsonAsync()).GetProperty("id").GetInt32();
        await (await customer.PostFormAsync("/api/complaints", Form(), Guid.NewGuid().ToString())).ShouldBeAsync(409, "OPEN_COMPLAINT_EXISTS");

        Assert.Equal(HttpStatusCode.Forbidden, (await technician.GetAsync($"/api/admin/complaints/{complaintId}")).StatusCode);
        var detail = await admin.GetJsonAsync<JsonElement>($"/api/admin/complaints/{complaintId}");
        Assert.Equal("OPEN", detail.GetProperty("complaint").GetProperty("status").GetString());

        var noNote = await admin.PostJsonAsync($"/api/admin/complaints/{complaintId}/resolve", new { action = "TECHNICIAN_PENALTY", note = "" });
        await noNote.ShouldBeAsync(400, "VALIDATION_FAILED");
        var resolved = await admin.PostJsonAsync($"/api/admin/complaints/{complaintId}/resolve", new { action = "TECHNICIAN_PENALTY", note = "Warning issued to the technician." });
        await resolved.ShouldBeAsync(200);
        var body = await resolved.JsonAsync();
        Assert.Equal("RESOLVED", body.GetProperty("status").GetString());
        Assert.NotNull(body.GetProperty("resolvedAt").GetString());

        var logs = await admin.GetJsonAsync<JsonElement>("/api/admin/audit-logs?entityType=Complaint");
        Assert.True(logs.GetProperty("totalCount").GetInt32() >= 1);
    }

    [Fact]
    public async Task Support_chat_requires_language_first_and_degrades_gracefully_without_gemini()
    {
        var customer = await _factory.RegisterCustomerAsync("chatbot@example.com");
        var created = await customer.PostJsonAsync("/api/chat/sessions", null);
        await created.ShouldBeAsync(201);
        var session = await created.JsonAsync();
        var id = session.GetProperty("id").GetString();
        Assert.False(session.GetProperty("assistantAvailable").GetBoolean());

        await (await customer.PostJsonAsync($"/api/chat/sessions/{id}/messages", new { content = "My AC is not cooling" })).ShouldBeAsync(422, "CHAT_LANGUAGE_REQUIRED");
        await (await customer.PostJsonAsync($"/api/chat/sessions/{id}/language", new { language = "fr" })).ShouldBeAsync(400, "VALIDATION_FAILED");
        var lang = await customer.PostJsonAsync($"/api/chat/sessions/{id}/language", new { language = "en" });
        await lang.ShouldBeAsync(200);

        var reply = await customer.PostJsonAsync($"/api/chat/sessions/{id}/messages", new { content = "My AC is not cooling" });
        await reply.ShouldBeAsync(200);
        var replyBody = await reply.JsonAsync();
        Assert.False(string.IsNullOrWhiteSpace(replyBody.GetProperty("reply").GetProperty("content").GetString()));
        // Without a key the backend answers with a marked fallback and a stable reason code — never a silent failure.
        Assert.Equal("FALLBACK", replyBody.GetProperty("assistantStatus").GetString());
        Assert.Equal("ASSISTANT_NOT_CONFIGURED", replyBody.GetProperty("fallbackReason").GetString());
        Assert.Contains("not processed", replyBody.GetProperty("reply").GetProperty("content").GetString());
        var raw = await reply.Content.ReadAsStringAsync();
        Assert.DoesNotContain("apiKey", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("AIza", raw);

        // Admin diagnostics: configuration without secrets + a live probe that reports NotConfigured; customers get 403.
        var admin = await _factory.AdminAsync();
        var status = await admin.GetJsonAsync<JsonElement>("/api/admin/assistant/status");
        Assert.False(status.GetProperty("configured").GetBoolean());
        Assert.Equal("gemini-3.5-flash-lite", status.GetProperty("model").GetString());
        Assert.Equal("generativelanguage.googleapis.com", status.GetProperty("baseUrlHost").GetString());
        Assert.False(status.TryGetProperty("apiKey", out _));
        var probe = await admin.PostJsonAsync("/api/admin/assistant/probe", null);
        await probe.ShouldBeAsync(200);
        var probeBody = await probe.JsonAsync();
        Assert.False(probeBody.GetProperty("ok").GetBoolean());
        Assert.Equal("NotConfigured", probeBody.GetProperty("failure").GetString());
        Assert.Equal("ASSISTANT_NOT_CONFIGURED", probeBody.GetProperty("failureCode").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync("/api/admin/assistant/status")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.PostJsonAsync("/api/admin/assistant/probe", null)).StatusCode);

        await (await customer.PostJsonAsync($"/api/chat/sessions/{id}/messages", new { content = new string('x', 1001) })).ShouldBeAsync(400, "VALIDATION_FAILED");

        var other = await _factory.RegisterCustomerAsync("chatbot-other@example.com");
        Assert.Contains((await other.GetAsync($"/api/chat/sessions/{id}")).StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.Forbidden });
    }

    [Fact]
    public async Task Community_is_technician_only_and_admin_can_moderate()
    {
        var technician = await _factory.DemoTechnicianAsync();
        var admin = await _factory.AdminAsync();
        var post = await technician.PostJsonAsync("/api/community/posts", new { title = "Best torque for brass fittings?", content = "Sharing what worked for me on old Cairo buildings.", tags = new[] { "plumbing", "tips" } });
        await post.ShouldBeAsync(201);
        var postId = (await post.JsonAsync()).GetProperty("id").GetInt32();
        await (await technician.PostJsonAsync($"/api/community/posts/{postId}/comments", new { content = "Thanks, useful." })).ShouldBeAsync(201);

        var customer = await _factory.RegisterCustomerAsync("community-customer@example.com");
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync("/api/community/posts")).StatusCode);

        await (await admin.PostJsonAsync($"/api/admin/community/posts/{postId}/moderate?status=Hidden", new { reason = "Contains a phone number." })).ShouldBeAsync(204);
        Assert.Equal(HttpStatusCode.NotFound, (await technician.GetAsync($"/api/community/posts/{postId}")).StatusCode);
        var visibleToAdmin = await admin.GetJsonAsync<JsonElement>("/api/community/posts?includeHidden=true");
        Assert.Contains(visibleToAdmin.GetProperty("items").EnumerateArray(), p => p.GetProperty("id").GetInt32() == postId);
    }
}
