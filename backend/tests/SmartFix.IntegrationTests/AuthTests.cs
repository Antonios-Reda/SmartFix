using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace SmartFix.IntegrationTests;

[Collection(ApiCollection.Name)]
public class AuthTests
{
    private readonly SmartFixFactory _factory;
    public AuthTests(SmartFixFactory factory) => _factory = factory;

    [Fact]
    public async Task Register_sets_httponly_cookies_and_me_returns_profile()
    {
        var client = await _factory.CreateApiClientAsync();
        var response = await client.PostJsonAsync("/api/auth/register/customer", new { fullName = "Mona Ali", email = "mona@example.com", password = "Strong-Pass-123", phone = "01000000009", preferredLanguage = "ar" });
        await response.ShouldBeAsync(201);

        var cookies = response.Headers.GetValues("Set-Cookie").ToList();
        var access = Assert.Single(cookies, c => c.StartsWith("sf_access="));
        var refresh = Assert.Single(cookies, c => c.StartsWith("sf_refresh="));
        Assert.Contains("httponly", access, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", access, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/api/auth", refresh, StringComparison.OrdinalIgnoreCase);
        var body = await response.JsonAsync();
        Assert.False(body.TryGetProperty("accessToken", out _), "tokens must never be returned in the body");

        var me = await client.GetJsonAsync<JsonElement>("/api/auth/me");
        Assert.Equal("Customer", me.GetProperty("role").GetString());
        Assert.Equal("mona@example.com", me.GetProperty("email").GetString());
    }

    [Fact]
    public async Task Duplicate_email_is_rejected_across_account_types()
    {
        await _factory.RegisterCustomerAsync("shared@example.com");
        var client = await _factory.CreateApiClientAsync();
        var response = await client.PostJsonAsync("/api/auth/register/technician", new
        {
            fullName = "Tech Shared", nickname = "Sharedtech", email = "SHARED@example.com", password = "Strong-Pass-123", phone = "01000000010",
            preferredLanguage = "ar", bio = "", yearsOfExperience = 3, skillCategoryIds = new[] { 1 }, areaIds = new[] { 1 }
        });
        await response.ShouldBeAsync(409, "EMAIL_ALREADY_REGISTERED");
    }

    [Fact]
    public async Task Weak_passwords_and_invalid_phones_fail_validation_with_codes()
    {
        var client = await _factory.CreateApiClientAsync();
        var response = await client.PostJsonAsync("/api/auth/register/customer", new { fullName = "X", email = "bad", password = "short", phone = "abc", preferredLanguage = "fr" });
        await response.ShouldBeAsync(400, "VALIDATION_FAILED");
        var details = (await response.JsonAsync()).GetProperty("details");
        Assert.Contains("PASSWORD_TOO_SHORT", details.GetProperty("password").EnumerateArray().Select(e => e.GetString()));
        Assert.Contains("INVALID_EMAIL", details.GetProperty("email").EnumerateArray().Select(e => e.GetString()));
        Assert.Contains("INVALID_PHONE", details.GetProperty("phone").EnumerateArray().Select(e => e.GetString()));
        Assert.Contains("INVALID_LANGUAGE", details.GetProperty("preferredLanguage").EnumerateArray().Select(e => e.GetString()));
    }

    [Fact]
    public async Task Login_errors_are_generic_and_account_locks_after_five_failures()
    {
        await _factory.RegisterCustomerAsync("lock@example.com");
        var client = await _factory.CreateApiClientAsync();
        var unknown = await client.PostJsonAsync("/api/auth/login", new { email = "nobody@example.com", password = "Whatever-123456", role = "Customer" });
        await unknown.ShouldBeAsync(401, "INVALID_CREDENTIALS");

        for (var i = 0; i < 5; i++)
        {
            var wrong = await client.PostJsonAsync("/api/auth/login", new { email = "lock@example.com", password = "Wrong-Password-1", role = "Customer" });
            await wrong.ShouldBeAsync(401, "INVALID_CREDENTIALS");
        }
        var locked = await client.PostJsonAsync("/api/auth/login", new { email = "lock@example.com", password = "Customer-Pass-12345", role = "Customer" });
        await locked.ShouldBeAsync(423, "ACCOUNT_LOCKED");
    }

    [Fact]
    public async Task Role_mismatch_on_login_is_rejected_generically()
    {
        await _factory.RegisterCustomerAsync("rolemix@example.com");
        var client = await _factory.CreateApiClientAsync();
        var response = await client.PostJsonAsync("/api/auth/login", new { email = "rolemix@example.com", password = "Customer-Pass-12345", role = "Admin" });
        await response.ShouldBeAsync(401, "INVALID_CREDENTIALS");
    }

    [Fact]
    public async Task Unsafe_requests_without_csrf_header_are_rejected()
    {
        var client = await _factory.RegisterCustomerAsync("csrf@example.com");
        var response = await client.PostJsonAsync("/api/auth/logout", null, includeCsrf: false);
        await response.ShouldBeAsync(403, "CSRF_VALIDATION_FAILED");
        var ok = await client.PostJsonAsync("/api/auth/logout", null);
        Assert.Equal(HttpStatusCode.NoContent, ok.StatusCode);
    }

    [Fact]
    public async Task Refresh_rotates_and_reuse_revokes_the_family()
    {
        var client = await _factory.RegisterCustomerAsync("refresh@example.com");
        var cookieContainer = GetCookieContainer(client);
        var authUri = new Uri(client.Http.BaseAddress!, "/api/auth/refresh");
        var firstRefresh = cookieContainer.GetCookies(authUri)["sf_refresh"]!.Value;

        var r1 = await client.PostJsonAsync("/api/auth/refresh", null);
        await r1.ShouldBeAsync(200);
        var secondRefresh = cookieContainer.GetCookies(authUri)["sf_refresh"]!.Value;
        Assert.NotEqual(firstRefresh, secondRefresh);

        // Replay the old (rotated) token → reuse detected, whole family revoked.
        cookieContainer.Add(authUri, new Cookie("sf_refresh", firstRefresh, "/api/auth"));
        var reuse = await client.PostJsonAsync("/api/auth/refresh", null);
        await reuse.ShouldBeAsync(401, "TOKEN_REUSE_DETECTED");

        cookieContainer.Add(authUri, new Cookie("sf_refresh", secondRefresh, "/api/auth"));
        var afterRevocation = await client.PostJsonAsync("/api/auth/refresh", null);
        Assert.Equal(HttpStatusCode.Unauthorized, afterRevocation.StatusCode);
    }

    [Fact]
    public async Task Password_reset_flow_with_single_use_token()
    {
        var client = await _factory.RegisterCustomerAsync("reset@example.com");
        var forgot = await client.PostJsonAsync("/api/auth/forgot-password", new { email = "reset@example.com", role = "Customer" });
        await forgot.ShouldBeAsync(202);
        var token = (await forgot.JsonAsync()).GetProperty("developmentToken").GetString();
        Assert.False(string.IsNullOrEmpty(token));

        var unknown = await client.PostJsonAsync("/api/auth/forgot-password", new { email = "ghost@example.com", role = "Customer" });
        await unknown.ShouldBeAsync(202); // no enumeration

        var reset = await client.PostJsonAsync("/api/auth/reset-password", new { token, newPassword = "Brand-New-Pass-99" });
        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
        var again = await client.PostJsonAsync("/api/auth/reset-password", new { token, newPassword = "Another-Pass-99" });
        await again.ShouldBeAsync(400, "INVALID_TOKEN");

        await _factory.LoginAsync("reset@example.com", "Brand-New-Pass-99", "Customer");
    }

    [Fact]
    public async Task Protected_endpoints_require_authentication_and_role()
    {
        var anon = await _factory.CreateApiClientAsync();
        await (await anon.GetAsync("/api/customers/me")).ShouldBeAsync(401, "UNAUTHORIZED");

        var customer = await _factory.RegisterCustomerAsync("roles@example.com");
        await (await customer.GetAsync("/api/admin/dashboard")).ShouldBeAsync(403, "FORBIDDEN");
        await (await customer.GetAsync("/api/technicians/me")).ShouldBeAsync(403, "FORBIDDEN");
        await (await customer.GetAsync("/api/community/posts")).ShouldBeAsync(403, "FORBIDDEN");
    }

    [Fact]
    public async Task Security_headers_are_present()
    {
        var client = await _factory.CreateApiClientAsync();
        var response = await client.GetAsync("/api/catalog/categories");
        response.EnsureSuccessStatusCode();
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Contains("frame-ancestors 'none'", response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Contains("geolocation=(self)", response.Headers.GetValues("Permissions-Policy").Single());
        Assert.True(response.Headers.Contains("Referrer-Policy"));
        Assert.True(response.Headers.Contains("X-Correlation-Id"));
    }

    private static CookieContainer GetCookieContainer(ApiClient client)
    {
        // WebApplicationFactory wraps the client in a CookieContainerHandler; reach its container through reflection.
        var handlerField = typeof(HttpMessageInvoker).GetField("_handler", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var handler = handlerField.GetValue(client.Http);
        while (handler is not null)
        {
            var prop = handler.GetType().GetProperty("Container");
            if (prop?.GetValue(handler) is CookieContainer container) return container;
            handler = (handler as DelegatingHandler)?.InnerHandler;
        }
        throw new InvalidOperationException("Cookie container not found.");
    }
}
