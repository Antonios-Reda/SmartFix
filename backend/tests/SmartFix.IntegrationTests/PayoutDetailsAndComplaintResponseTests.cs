using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace SmartFix.IntegrationTests;

/// <summary>
/// Suites A (technician payout account), B (payout workflow + destination snapshot) and C (technician complaints
/// portal + response thread) from the payout/complaints task. Everything runs through the HTTP API with real
/// authentication so authorization is exercised end to end.
/// </summary>
[Collection(ApiCollection.Name)]
public class PayoutDetailsAndComplaintResponseTests
{
    private const string ValidEgIban = "EG380019000500000000263180002";
    private readonly SmartFixFactory _factory;
    public PayoutDetailsAndComplaintResponseTests(SmartFixFactory factory) => _factory = factory;

    /// <summary>The API omits null properties (WhenWritingNull), so "absent" and "null" are the same thing.</summary>
    private static bool IsNull(JsonElement e, string property) => !e.TryGetProperty(property, out var v) || v.ValueKind == JsonValueKind.Null;

    /// <summary>Validation envelope: <c>details</c> is an object of field → [codes].</summary>
    private static bool HasFieldCode(JsonElement envelope, string field, string code) =>
        envelope.GetProperty("details").TryGetProperty(field, out var codes) && codes.EnumerateArray().Any(c => c.GetString() == code);

    private static object InstaPayBody(string identifier = "ahmed.ali@instapay", string? mobile = "01012345678", string holder = "Ahmed Ali") =>
        new { preferredMethod = "INSTAPAY", instaPayIdentifier = identifier, instaPayMobile = mobile, instaPayHolderName = holder };

    private static object BankBody(string account = "1234567890123", string? iban = ValidEgIban, string bank = "Banque Misr", string beneficiary = "Ahmed Ali") =>
        new { preferredMethod = "BANK_TRANSFER", bankName = bank, bankBeneficiaryName = beneficiary, bankAccountNumber = account, bankIban = iban };

    private static object BothBody(string preferred) => new
    {
        preferredMethod = preferred,
        instaPayIdentifier = "ahmed.ali@instapay", instaPayMobile = "01012345678", instaPayHolderName = "Ahmed Ali",
        bankName = "Banque Misr", bankBeneficiaryName = "Ahmed Ali", bankAccountNumber = "1234567890123", bankIban = ValidEgIban
    };

    // ------------------------------------------------------------------ A. technician payout account

    [Fact]
    public async Task A_Technician_creates_reads_edits_and_switches_preferred_payout_account()
    {
        var (technician, _) = await _factory.FreshTechnicianAsync("Payout Tech");

        // A1 not configured yet
        var empty = await technician.GetJsonAsync<JsonElement>("/api/technicians/me/payout-details");
        Assert.False(empty.GetProperty("configured").GetBoolean());
        Assert.True(IsNull(empty, "preferredMethod"));

        // A2 InstaPay only — bank fields are not required
        var created = await technician.PutJsonAsync("/api/technicians/me/payout-details", InstaPayBody());
        await created.ShouldBeAsync(200);
        var dto = await created.JsonAsync();
        Assert.True(dto.GetProperty("configured").GetBoolean());
        Assert.Equal("INSTAPAY", dto.GetProperty("preferredMethod").GetString());
        Assert.Equal("ahmed.ali@instapay", dto.GetProperty("instaPay").GetProperty("identifier").GetString());
        Assert.Equal("a•••@instapay", dto.GetProperty("instaPay").GetProperty("identifierMasked").GetString());
        Assert.Equal("•••• 5678", dto.GetProperty("instaPay").GetProperty("mobileMasked").GetString());
        Assert.True(IsNull(dto, "bank"));

        // A3 bank only — replaces the InstaPay group; IBAN/account are normalized
        var bank = await technician.PutJsonAsync("/api/technicians/me/payout-details", BankBody(account: "1234 5678 9012 3", iban: "eg38 0019 0005 0000 0000 2631 8000 2"));
        await bank.ShouldBeAsync(200);
        dto = await bank.JsonAsync();
        Assert.Equal("BANK_TRANSFER", dto.GetProperty("preferredMethod").GetString());
        Assert.True(IsNull(dto, "instaPay"));
        Assert.Equal("1234567890123", dto.GetProperty("bank").GetProperty("accountNumber").GetString());
        Assert.Equal(ValidEgIban, dto.GetProperty("bank").GetProperty("iban").GetString());
        Assert.Equal("•••• 0123", dto.GetProperty("bank").GetProperty("accountNumberMasked").GetString());
        Assert.Equal("EG•• •••• 0002", dto.GetProperty("bank").GetProperty("ibanMasked").GetString());

        // A4 both configured, InstaPay preferred; A5 switch the preferred method without re-entering anything else
        await (await technician.PutJsonAsync("/api/technicians/me/payout-details", BothBody("INSTAPAY"))).ShouldBeAsync(200);
        var both = await technician.GetJsonAsync<JsonElement>("/api/technicians/me/payout-details");
        Assert.Equal("INSTAPAY", both.GetProperty("preferredMethod").GetString());
        Assert.False(IsNull(both, "instaPay"));
        Assert.False(IsNull(both, "bank"));
        await (await technician.PutJsonAsync("/api/technicians/me/payout-details", BothBody("BANK_TRANSFER"))).ShouldBeAsync(200);
        Assert.Equal("BANK_TRANSFER", (await technician.GetJsonAsync<JsonElement>("/api/technicians/me/payout-details")).GetProperty("preferredMethod").GetString());

        // A6 stored encrypted: the clear-text identifiers never appear in the table, masked values do
        var row = await _factory.WithDbAsync(async db => await db.TechnicianPayoutDetails.AsNoTracking().SingleAsync(d => d.InstaPayHolderName == "Ahmed Ali" && d.BankName == "Banque Misr" && d.PreferredMethod == SmartFix.Domain.Enums.PaymentMethod.BANK_TRANSFER));
        Assert.DoesNotContain("1234567890123", row.BankAccountNumberEncrypted);
        Assert.DoesNotContain("ahmed.ali", row.InstaPayIdentifierEncrypted);
        Assert.DoesNotContain(ValidEgIban, row.BankIbanEncrypted);
        Assert.Equal("•••• 0123", row.BankAccountNumberMasked);
        Assert.StartsWith("v1:", row.BankAccountNumberEncrypted);

        // A7 the audit trail of the update carries masked values only
        var admin = await _factory.AdminAsync();
        var logs = await admin.GetJsonAsync<JsonElement>("/api/admin/audit-logs?entityType=Technician&pageSize=50");
        var payoutLogs = logs.GetProperty("items").EnumerateArray().Where(l => l.GetProperty("action").GetString()!.StartsWith("payout_details.")).ToList();
        Assert.NotEmpty(payoutLogs);
        Assert.All(payoutLogs, l => Assert.DoesNotContain("1234567890123", l.ToString()));
    }

    [Fact]
    public async Task A_Validation_requires_only_the_selected_method_and_rejects_bad_formats()
    {
        var (technician, _) = await _factory.FreshTechnicianAsync("Validation Tech");

        // A8 preferred InstaPay without any InstaPay fields → field-level REQUIRED codes, nothing about the bank group
        var missing = await technician.PutJsonAsync("/api/technicians/me/payout-details", new { preferredMethod = "INSTAPAY" });
        await missing.ShouldBeAsync(400, "VALIDATION_FAILED");
        var envelope = await missing.JsonAsync();
        Assert.True(HasFieldCode(envelope, "instaPayIdentifier", "REQUIRED"));
        Assert.True(HasFieldCode(envelope, "instaPayHolderName", "REQUIRED"));
        Assert.DoesNotContain(envelope.GetProperty("details").EnumerateObject(), d => d.Name.StartsWith("bank"));

        // A9 format checks: IBAN checksum, account number structure, InstaPay identifier, mobile, method
        async Task ExpectCode(object body, string field, string code)
        {
            var r = await technician.PutJsonAsync("/api/technicians/me/payout-details", body);
            await r.ShouldBeAsync(400, "VALIDATION_FAILED");
            var env = await r.JsonAsync();
            Assert.True(HasFieldCode(env, field, code), $"expected {field}:{code} in {env.GetProperty("details")}");
        }
        await ExpectCode(BankBody(iban: "EG390019000500000000263180002"), "bankIban", "INVALID_IBAN");
        await ExpectCode(BankBody(account: "12AB"), "bankAccountNumber", "INVALID_ACCOUNT_NUMBER");
        await ExpectCode(BankBody(account: "12345"), "bankAccountNumber", "INVALID_ACCOUNT_NUMBER");
        await ExpectCode(InstaPayBody(identifier: "ahmed@"), "instaPayIdentifier", "INVALID_INSTAPAY_IDENTIFIER");
        await ExpectCode(InstaPayBody(mobile: "12"), "instaPayMobile", "INVALID_PHONE");
        await ExpectCode(InstaPayBody(holder: "A"), "instaPayHolderName", "INVALID_LENGTH");
        await ExpectCode(new { preferredMethod = "CASH", instaPayIdentifier = "ahmed@instapay", instaPayHolderName = "Ahmed Ali" }, "preferredMethod", "INVALID_METHOD");
        await ExpectCode(InstaPayBody(identifier: new string('a', 101) + "@instapay"), "instaPayIdentifier", "TOO_LONG");
        // a partially filled optional group is validated, not silently dropped
        await ExpectCode(new { preferredMethod = "BANK_TRANSFER", bankName = "CIB", bankBeneficiaryName = "Ahmed Ali", bankAccountNumber = "1234567890", instaPayMobile = "01012345678" }, "instaPayIdentifier", "REQUIRED");

        // valid Egyptian formats are accepted (Arabic names, mobile as InstaPay identifier, spaced IBAN)
        await (await technician.PutJsonAsync("/api/technicians/me/payout-details", new { preferredMethod = "INSTAPAY", instaPayIdentifier = "01012345678", instaPayHolderName = "أحمد علي" })).ShouldBeAsync(200);
        await (await technician.PutJsonAsync("/api/technicians/me/payout-details", new { preferredMethod = "BANK_TRANSFER", bankName = "البنك الأهلي المصري", bankBeneficiaryName = "أحمد علي", bankAccountNumber = "1234 5678 9012 3456", bankIban = "EG38 0019 0005 0000 0000 2631 8000 2" })).ShouldBeAsync(200);
        // nothing stays configured when no group is sent at all
        await (await technician.PutJsonAsync("/api/technicians/me/payout-details", new { preferredMethod = "BANK_TRANSFER" })).ShouldBeAsync(400, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task A_Payout_account_is_private_to_its_owner_and_administrators()
    {
        var (owner, ownerId) = await _factory.FreshTechnicianAsync("Owner Tech");
        var (other, otherId) = await _factory.FreshTechnicianAsync("Other Tech");
        var customer = await _factory.RegisterCustomerAsync($"payout-customer-{Guid.NewGuid():N}@example.com");
        var admin = await _factory.AdminAsync();
        await (await owner.PutJsonAsync("/api/technicians/me/payout-details", BothBody("INSTAPAY"))).ShouldBeAsync(200);

        // A10 customers cannot read or write payout details
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync("/api/technicians/me/payout-details")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.PutJsonAsync("/api/technicians/me/payout-details", InstaPayBody())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync($"/api/admin/technicians/{ownerId}/payout-details")).StatusCode);
        // A11 anonymous callers are rejected
        var anon = await _factory.CreateApiClientAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/technicians/me/payout-details")).StatusCode);
        // A12 no IDOR: another technician sees only its own (empty) row and cannot use the admin route
        Assert.False((await other.GetJsonAsync<JsonElement>("/api/technicians/me/payout-details")).GetProperty("configured").GetBoolean());
        Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync($"/api/admin/technicians/{ownerId}/payout-details")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync($"/api/admin/technicians/{otherId}/payout-details")).StatusCode);

        // A13 never exposed through profile endpoints or public technician data
        var profile = await owner.GetJsonAsync<JsonElement>("/api/technicians/me");
        Assert.DoesNotContain("instapay", profile.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("1234567890123", profile.ToString());
        var publicProfile = await customer.GetAsync($"/api/technicians/{ownerId}/public");
        await publicProfile.ShouldBeAsync(200);
        var text = await publicProfile.Content.ReadAsStringAsync();
        Assert.DoesNotContain("instapay", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("1234567890123", text);
        Assert.DoesNotContain("payout", text, StringComparison.OrdinalIgnoreCase);
        var adminProfile = await admin.GetJsonAsync<JsonElement>($"/api/admin/technicians/{ownerId}");
        Assert.DoesNotContain("1234567890123", adminProfile.ToString());

        // A14 administrators read the full details through the dedicated route, and the read is audited
        var adminView = await admin.GetJsonAsync<JsonElement>($"/api/admin/technicians/{ownerId}/payout-details");
        Assert.True(adminView.GetProperty("configured").GetBoolean());
        Assert.Equal("ahmed.ali@instapay", adminView.GetProperty("instaPay").GetProperty("identifier").GetString());
        Assert.Equal("1234567890123", adminView.GetProperty("bank").GetProperty("accountNumber").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync("/api/admin/technicians/999999/payout-details")).StatusCode);
        var logs = await admin.GetJsonAsync<JsonElement>("/api/admin/audit-logs?entityType=Technician&pageSize=50");
        Assert.Contains(logs.GetProperty("items").EnumerateArray(), l => l.GetProperty("action").GetString() == "payout_details.viewed" && l.GetProperty("entityId").GetString() == ownerId.ToString());
    }

    // ------------------------------------------------------------------ B. payout workflow

    /// <summary>Drives a bank-transfer booking to the point where the payout is AVAILABLE; returns the payout id.</summary>
    private static async Task<int> AvailablePayoutAsync(ApiClient customer, ApiClient technician, ApiClient admin, int techId)
    {
        var requestId = await TestData.CreateRequestAsync(customer);
        var bookingId = await TestData.CreateBookingAsync(customer, requestId, techId);
        (await technician.PostJsonAsync($"/api/bookings/{bookingId}/accept", null)).EnsureSuccessStatusCode();
        var method = await customer.PostJsonAsync($"/api/bookings/{bookingId}/payment/method", new { method = "BANK_TRANSFER" });
        await method.ShouldBeAsync(200);
        var paymentId = (await method.JsonAsync()).GetProperty("id").GetInt32();
        await (await customer.PostFormAsync($"/api/payments/{paymentId}/proof", TestData.ProofForm("ref-" + Guid.NewGuid().ToString("N")[..8]), Guid.NewGuid().ToString())).ShouldBeAsync(200);
        await (await admin.PostJsonAsync($"/api/admin/payments/{paymentId}/verify", null)).ShouldBeAsync(200);
        await TestData.SetStatusAsync(technician, bookingId, "ON_THE_WAY");
        await TestData.SetStatusAsync(technician, bookingId, "ARRIVED");
        await TestData.UploadPhotosAsync(technician, bookingId, "BEFORE");
        await TestData.SetStatusAsync(technician, bookingId, "IN_PROGRESS");
        await TestData.UploadPhotosAsync(technician, bookingId, "AFTER");
        await TestData.SetStatusAsync(technician, bookingId, "COMPLETED");
        var payouts = await technician.GetJsonAsync<JsonElement>("/api/payments/payouts/me");
        var payout = payouts.GetProperty("items").EnumerateArray().Single(p => p.GetProperty("bookingId").GetInt32() == bookingId);
        Assert.Equal("AVAILABLE", payout.GetProperty("status").GetString());
        return payout.GetProperty("id").GetInt32();
    }

    [Fact]
    public async Task B_Admin_sees_preferred_destination_records_the_transfer_and_the_snapshot_is_immutable()
    {
        var customer = await _factory.RegisterCustomerAsync($"payout-flow-{Guid.NewGuid():N}@example.com");
        var (technician, techId) = await _factory.FreshTechnicianAsync("Flow Tech");
        var admin = await _factory.AdminAsync();
        var payoutId = await AvailablePayoutAsync(customer, technician, admin, techId);

        // B1 no payout account yet → MISSING in the admin list and in the detail; the transfer cannot be recorded
        var listed = (await admin.GetJsonAsync<JsonElement>("/api/admin/payouts?status=AVAILABLE&pageSize=50")).GetProperty("items").EnumerateArray().Single(p => p.GetProperty("id").GetInt32() == payoutId);
        Assert.Equal("MISSING", listed.GetProperty("destination").GetProperty("state").GetString());
        var detail = await admin.GetJsonAsync<JsonElement>($"/api/admin/payouts/{payoutId}");
        Assert.False(detail.GetProperty("technicianPayoutDetails").GetProperty("configured").GetBoolean());
        Assert.True(IsNull(detail, "snapshot"));
        await (await admin.PostJsonAsync($"/api/admin/payouts/{payoutId}/mark-paid", new { method = "BANK_TRANSFER", bankTransferReference = "TRX-NO-DEST" })).ShouldBeAsync(422, "PAYOUT_DESTINATION_MISSING");
        Assert.Equal("AVAILABLE", (await admin.GetJsonAsync<JsonElement>($"/api/admin/payouts/{payoutId}")).GetProperty("payout").GetProperty("status").GetString());

        // B2 technician configures both methods with InstaPay preferred → admin sees the preferred one by default, masked in the list, full in the detail
        await (await technician.PutJsonAsync("/api/technicians/me/payout-details", BothBody("INSTAPAY"))).ShouldBeAsync(200);
        listed = (await admin.GetJsonAsync<JsonElement>("/api/admin/payouts?status=AVAILABLE&pageSize=50")).GetProperty("items").EnumerateArray().Single(p => p.GetProperty("id").GetInt32() == payoutId);
        var dest = listed.GetProperty("destination");
        Assert.Equal("CONFIGURED", dest.GetProperty("state").GetString());
        Assert.Equal("INSTAPAY", dest.GetProperty("method").GetString());
        Assert.True(dest.GetProperty("isPreferred").GetBoolean());
        Assert.True(dest.GetProperty("hasAlternative").GetBoolean());
        Assert.Equal("a•••@instapay", dest.GetProperty("instaPayIdentifierMasked").GetString());
        Assert.DoesNotContain("ahmed.ali@instapay", listed.ToString());
        detail = await admin.GetJsonAsync<JsonElement>($"/api/admin/payouts/{payoutId}");
        Assert.Equal("ahmed.ali@instapay", detail.GetProperty("technicianPayoutDetails").GetProperty("instaPay").GetProperty("identifier").GetString());
        Assert.Equal("1234567890123", detail.GetProperty("technicianPayoutDetails").GetProperty("bank").GetProperty("accountNumber").GetString());

        // B3 the technician's own earnings page shows the masked destination too, never the full value of somebody else
        var mine = (await technician.GetJsonAsync<JsonElement>("/api/payments/payouts/me")).GetProperty("items").EnumerateArray().Single(p => p.GetProperty("id").GetInt32() == payoutId);
        Assert.Equal("CONFIGURED", mine.GetProperty("destination").GetProperty("state").GetString());

        // B4 the administrator transfers through the alternative (bank) method → the snapshot records what was actually used
        var paid = await admin.PostJsonAsync($"/api/admin/payouts/{payoutId}/mark-paid", new { method = "BANK_TRANSFER", bankTransferReference = "TRX-BANK-1", note = "weekly run" });
        await paid.ShouldBeAsync(200);
        var paidJson = await paid.JsonAsync();
        Assert.Equal("PAID", paidJson.GetProperty("status").GetString());
        var snap = paidJson.GetProperty("destination");
        Assert.Equal("SNAPSHOT", snap.GetProperty("state").GetString());
        Assert.Equal("BANK_TRANSFER", snap.GetProperty("method").GetString());
        Assert.Equal("TECHNICIAN_PROFILE", snap.GetProperty("source").GetString());
        Assert.Equal("Banque Misr", snap.GetProperty("bankName").GetString());
        Assert.Equal("•••• 0123", snap.GetProperty("accountNumberMasked").GetString());
        Assert.Equal("EG•• •••• 0002", snap.GetProperty("ibanMasked").GetString());
        Assert.DoesNotContain("1234567890123", paidJson.ToString());

        // B5 full snapshot for the administrator: beneficiary, account, IBAN, reference, date, admin
        detail = await admin.GetJsonAsync<JsonElement>($"/api/admin/payouts/{payoutId}");
        var full = detail.GetProperty("snapshot");
        Assert.Equal("1234567890123", full.GetProperty("accountIdentifier").GetString());
        Assert.Equal(ValidEgIban, full.GetProperty("iban").GetString());
        Assert.Equal("Ahmed Ali", full.GetProperty("holderName").GetString());
        Assert.Equal("TRX-BANK-1", full.GetProperty("transferReference").GetString());
        Assert.True(full.GetProperty("recordedByAdminId").GetInt32() > 0);
        Assert.False(full.GetProperty("decryptionFailed").GetBoolean());

        // B6 the technician changes the account afterwards → the PAID record keeps the old destination
        await (await technician.PutJsonAsync("/api/technicians/me/payout-details", BankBody(account: "9999888877776666", iban: null, bank: "CIB", beneficiary: "Ahmed A. Ali"))).ShouldBeAsync(200);
        detail = await admin.GetJsonAsync<JsonElement>($"/api/admin/payouts/{payoutId}");
        Assert.Equal("1234567890123", detail.GetProperty("snapshot").GetProperty("accountIdentifier").GetString());
        Assert.Equal("Banque Misr", detail.GetProperty("snapshot").GetProperty("bankName").GetString());
        Assert.Equal("CIB", detail.GetProperty("technicianPayoutDetails").GetProperty("bank").GetProperty("bankName").GetString()); // current profile differs
        var paidList = (await admin.GetJsonAsync<JsonElement>("/api/admin/payouts?status=PAID&pageSize=50")).GetProperty("items").EnumerateArray().Single(p => p.GetProperty("id").GetInt32() == payoutId);
        Assert.Equal("•••• 0123", paidList.GetProperty("destination").GetProperty("accountNumberMasked").GetString());

        // B7 idempotent retry with the same reference keeps the single snapshot; a different reference is rejected
        await (await admin.PostJsonAsync($"/api/admin/payouts/{payoutId}/mark-paid", new { method = "BANK_TRANSFER", bankTransferReference = "TRX-BANK-1" })).ShouldBeAsync(200);
        await (await admin.PostJsonAsync($"/api/admin/payouts/{payoutId}/mark-paid", new { method = "INSTAPAY", bankTransferReference = "TRX-OTHER" })).ShouldBeAsync(422, "INVALID_PAYMENT_STATE");
        var snapshots = await _factory.WithDbAsync(db => db.PayoutDestinationSnapshots.CountAsync(s => s.PayoutId == payoutId));
        Assert.Equal(1, snapshots);

        // B8 the audit row for the payment never contains the full account number
        var logs = await admin.GetJsonAsync<JsonElement>("/api/admin/audit-logs?entityType=Payout&pageSize=50");
        var paidLog = logs.GetProperty("items").EnumerateArray().First(l => l.GetProperty("action").GetString() == "payout.paid" && l.GetProperty("entityId").GetString() == payoutId.ToString());
        Assert.DoesNotContain("1234567890123", paidLog.ToString());
        using (var meta = JsonDocument.Parse(paidLog.GetProperty("metadataJson").GetString()!))
        {
            Assert.Equal("•••• 0123", meta.RootElement.GetProperty("destination").GetString());
            Assert.Equal("TECHNICIAN_PROFILE", meta.RootElement.GetProperty("destinationSource").GetString());
        }

        // B9 only administrators can read payout details / snapshots
        Assert.Equal(HttpStatusCode.Forbidden, (await technician.GetAsync($"/api/admin/payouts/{payoutId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync($"/api/admin/payouts/{payoutId}")).StatusCode);
    }

    [Fact]
    public async Task B_Admin_entered_destination_is_recorded_when_the_technician_has_none_and_cash_creates_no_payout()
    {
        var customer = await _factory.RegisterCustomerAsync($"payout-manual-{Guid.NewGuid():N}@example.com");
        var (technician, techId) = await _factory.FreshTechnicianAsync("Manual Tech");
        var admin = await _factory.AdminAsync();
        var payoutId = await AvailablePayoutAsync(customer, technician, admin, techId);

        // B10 the administrator records the destination that was actually used (ADMIN_ENTERED), validated like the technician's own
        await (await admin.PostJsonAsync($"/api/admin/payouts/{payoutId}/mark-paid", new { method = "INSTAPAY", bankTransferReference = "TRX-MANUAL", destination = new { holderName = "Ahmed Ali", instaPayIdentifier = "bad@" } })).ShouldBeAsync(400, "VALIDATION_FAILED");
        var paid = await admin.PostJsonAsync($"/api/admin/payouts/{payoutId}/mark-paid", new { method = "INSTAPAY", bankTransferReference = "TRX-MANUAL", destination = new { holderName = "Ahmed Ali", instaPayIdentifier = "01099998888" } });
        await paid.ShouldBeAsync(200);
        var dest = (await paid.JsonAsync()).GetProperty("destination");
        Assert.Equal("SNAPSHOT", dest.GetProperty("state").GetString());
        Assert.Equal("ADMIN_ENTERED", dest.GetProperty("source").GetString());
        Assert.Equal("•••• 8888", dest.GetProperty("instaPayIdentifierMasked").GetString());
        var full = (await admin.GetJsonAsync<JsonElement>($"/api/admin/payouts/{payoutId}")).GetProperty("snapshot");
        Assert.Equal("01099998888", full.GetProperty("accountIdentifier").GetString());

        // B11 cash bookings: commission debt, no payout row, nothing to transfer
        var cashRequest = await TestData.CreateRequestAsync(customer);
        var cashBooking = await TestData.CreateBookingAsync(customer, cashRequest, techId);
        await TestData.CompleteBookingAsync(technician, cashBooking);
        var mine = await technician.GetJsonAsync<JsonElement>("/api/payments/payouts/me");
        Assert.DoesNotContain(mine.GetProperty("items").EnumerateArray(), p => p.GetProperty("bookingId").GetInt32() == cashBooking);
        var account = await technician.GetJsonAsync<JsonElement>("/api/payments/commission/me");
        Assert.True(account.GetProperty("outstandingAmount").GetDecimal() > 0);
    }

    [Fact]
    public async Task B_Payouts_paid_before_snapshots_existed_report_destination_unavailable()
    {
        var customer = await _factory.RegisterCustomerAsync($"payout-legacy-{Guid.NewGuid():N}@example.com");
        var (technician, techId) = await _factory.FreshTechnicianAsync("Legacy Tech");
        var admin = await _factory.AdminAsync();
        var payoutId = await AvailablePayoutAsync(customer, technician, admin, techId);
        // simulate a historical PAID row written by the previous release (no snapshot)
        await _factory.WithDbAsync(async db =>
        {
            var p = await db.Payouts.SingleAsync(x => x.Id == payoutId);
            p.Status = SmartFix.Domain.Enums.PayoutStatus.PAID; p.PaidAt = DateTime.UtcNow.AddDays(-30); p.Method = SmartFix.Domain.Enums.PaymentMethod.INSTAPAY; p.BankTransferReference = "LEGACY-1";
            return await db.SaveChangesAsync();
        });
        var detail = await admin.GetJsonAsync<JsonElement>($"/api/admin/payouts/{payoutId}");
        Assert.Equal("UNAVAILABLE", detail.GetProperty("payout").GetProperty("destination").GetProperty("state").GetString());
        Assert.True(IsNull(detail, "snapshot"));
        Assert.True(IsNull(detail.GetProperty("payout").GetProperty("destination"), "accountNumberMasked")); // nothing fabricated
    }

    // ------------------------------------------------------------------ C. technician complaints

    private static async Task<int> FileComplaintAsync(ApiClient customer, int bookingId, string subject = "Technician was late")
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(bookingId.ToString()), "bookingId" },
            { new StringContent(subject), "subject" },
            { new StringContent("The technician arrived two hours after the agreed time without notice."), "description" },
            { TestData.File(TestData.Jpeg(), "image/jpeg"), "evidence", "proof.jpg" }
        };
        var created = await customer.PostFormAsync("/api/complaints", form, Guid.NewGuid().ToString());
        await created.ShouldBeAsync(201);
        return (await created.JsonAsync()).GetProperty("id").GetInt32();
    }

    [Fact]
    public async Task C_Technician_sees_only_own_complaints_with_evidence_and_filters()
    {
        var customer = await _factory.RegisterCustomerAsync($"complaints-customer-{Guid.NewGuid():N}@example.com");
        var (technician, techId) = await _factory.FreshTechnicianAsync("Complained Tech");
        var (otherTech, otherId) = await _factory.FreshTechnicianAsync("Innocent Tech");
        var admin = await _factory.AdminAsync();

        var requestId = await TestData.CreateRequestAsync(customer);
        var bookingId = await TestData.CreateBookingAsync(customer, requestId, techId);
        (await technician.PostJsonAsync($"/api/bookings/{bookingId}/accept", null)).EnsureSuccessStatusCode();
        var complaintId = await FileComplaintAsync(customer, bookingId);
        var otherRequest = await TestData.CreateRequestAsync(customer);
        var otherBooking = await TestData.CreateBookingAsync(customer, otherRequest, otherId);
        (await otherTech.PostJsonAsync($"/api/bookings/{otherBooking}/accept", null)).EnsureSuccessStatusCode();
        var otherComplaint = await FileComplaintAsync(customer, otherBooking, "Damaged the sink");

        // C1 list is scoped to the authenticated technician (backend-enforced, not a client filter)
        var mine = await technician.GetJsonAsync<JsonElement>("/api/complaints?pageSize=50");
        var ids = mine.GetProperty("items").EnumerateArray().Select(c => c.GetProperty("id").GetInt32()).ToList();
        Assert.Contains(complaintId, ids);
        Assert.DoesNotContain(otherComplaint, ids);
        var item = mine.GetProperty("items").EnumerateArray().Single(c => c.GetProperty("id").GetInt32() == complaintId);
        Assert.Equal(bookingId, item.GetProperty("bookingId").GetInt32());
        Assert.Equal("Technician was late", item.GetProperty("subject").GetString());
        Assert.True(item.GetProperty("technicianResponseRequired").GetBoolean());
        Assert.Equal(0, item.GetProperty("responseCount").GetInt32());
        Assert.NotNull(item.GetProperty("updatedAt").GetString());

        // C2 status filters are honoured server-side
        var open = await technician.GetJsonAsync<JsonElement>("/api/complaints?status=OPEN&pageSize=50");
        Assert.Contains(open.GetProperty("items").EnumerateArray(), c => c.GetProperty("id").GetInt32() == complaintId);
        var resolved = await technician.GetJsonAsync<JsonElement>("/api/complaints?status=RESOLVED&pageSize=50");
        Assert.DoesNotContain(resolved.GetProperty("items").EnumerateArray(), c => c.GetProperty("id").GetInt32() == complaintId);

        // C3 detail is readable by the technician the complaint is about, including the evidence file …
        var detail = await technician.GetJsonAsync<JsonElement>($"/api/complaints/{complaintId}");
        Assert.Equal("OPEN", detail.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Array, detail.GetProperty("responses").ValueKind);
        var evidenceUrl = detail.GetProperty("evidence").EnumerateArray().First().GetProperty("url").GetString()!;
        Assert.Equal(HttpStatusCode.OK, (await technician.GetAsync(evidenceUrl)).StatusCode);
        // … and no private customer data beyond what the booking already shows
        Assert.False(detail.TryGetProperty("customerEmail", out _));
        Assert.False(detail.TryGetProperty("customerPhone", out _));

        // C4 no IDOR: another technician gets 403 for the detail, the evidence and a response attempt
        Assert.Equal(HttpStatusCode.Forbidden, (await otherTech.GetAsync($"/api/complaints/{complaintId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await otherTech.GetAsync(evidenceUrl)).StatusCode);
        await (await otherTech.PostJsonAsync($"/api/complaints/{complaintId}/responses", new { content = "I was not even there." })).ShouldBeAsync(403, "FORBIDDEN");
        Assert.Equal(HttpStatusCode.NotFound, (await technician.GetAsync("/api/complaints/999999")).StatusCode);

        // C5 the technician cannot change status, resolve, delete or touch the admin routes
        await (await technician.PostJsonAsync($"/api/admin/complaints/{complaintId}/status", new { status = "UNDER_REVIEW" })).ShouldBeAsync(403, "FORBIDDEN");
        await (await technician.PostJsonAsync($"/api/admin/complaints/{complaintId}/resolve", new { action = "TECHNICIAN_PENALTY", note = "Nothing happened." })).ShouldBeAsync(403, "FORBIDDEN");
        Assert.Equal(HttpStatusCode.Forbidden, (await technician.GetAsync($"/api/admin/complaints/{complaintId}")).StatusCode);
        Assert.Contains((await technician.SendAsync(technician.Build(HttpMethod.Delete, $"/api/complaints/{complaintId}"))).StatusCode, new[] { HttpStatusCode.MethodNotAllowed, HttpStatusCode.NotFound, HttpStatusCode.Forbidden });
        Assert.Equal("OPEN", (await admin.GetJsonAsync<JsonElement>($"/api/complaints/{complaintId}")).GetProperty("status").GetString());
    }

    [Fact]
    public async Task C_Response_thread_is_role_aware_persisted_and_visible_to_admins()
    {
        var customer = await _factory.RegisterCustomerAsync($"thread-customer-{Guid.NewGuid():N}@example.com");
        var (technician, techId) = await _factory.FreshTechnicianAsync("Thread Tech");
        var admin = await _factory.AdminAsync();
        var requestId = await TestData.CreateRequestAsync(customer);
        var bookingId = await TestData.CreateBookingAsync(customer, requestId, techId);
        (await technician.PostJsonAsync($"/api/bookings/{bookingId}/accept", null)).EnsureSuccessStatusCode();
        var complaintId = await FileComplaintAsync(customer, bookingId);

        // C6 validation: empty / too short / too long
        await (await technician.PostJsonAsync($"/api/complaints/{complaintId}/responses", new { content = "" })).ShouldBeAsync(400, "VALIDATION_FAILED");
        await (await technician.PostJsonAsync($"/api/complaints/{complaintId}/responses", new { content = "ok" })).ShouldBeAsync(400, "VALIDATION_FAILED");
        await (await technician.PostJsonAsync($"/api/complaints/{complaintId}/responses", new { content = new string('x', 2001) })).ShouldBeAsync(400, "VALIDATION_FAILED");

        // C7 the technician responds; identity comes from the token (a spoofed senderId/role in the body is ignored)
        var responded = await technician.PostJsonAsync($"/api/complaints/{complaintId}/responses", new { content = "Traffic on the ring road delayed me; I called the customer twice.", senderRole = "Admin", senderId = 1 });
        await responded.ShouldBeAsync(200);
        var dto = await responded.JsonAsync();
        var first = dto.GetProperty("responses").EnumerateArray().Single();
        Assert.Equal("Technician", first.GetProperty("senderRole").GetString());
        Assert.Equal(techId, first.GetProperty("senderId").GetInt32());
        Assert.False(dto.GetProperty("technicianResponseRequired").GetBoolean());
        Assert.Equal(1, dto.GetProperty("responseCount").GetInt32());
        Assert.Equal("OPEN", dto.GetProperty("status").GetString()); // responding never changes the status

        // C8 customer and admin reply in the same thread; everyone involved sees sender roles and timestamps in order
        await (await customer.PostJsonAsync($"/api/complaints/{complaintId}/responses", new { content = "You never called me." })).ShouldBeAsync(200);
        await (await admin.PostJsonAsync($"/api/complaints/{complaintId}/responses", new { content = "We are reviewing the call logs." })).ShouldBeAsync(200);
        var thread = (await technician.GetJsonAsync<JsonElement>($"/api/complaints/{complaintId}")).GetProperty("responses").EnumerateArray().ToList();
        Assert.Equal(new[] { "Technician", "Customer", "Admin" }, thread.Select(r => r.GetProperty("senderRole").GetString()).ToArray());
        Assert.All(thread, r => Assert.NotNull(r.GetProperty("createdAt").GetString()));
        Assert.All(thread, r => Assert.False(string.IsNullOrEmpty(r.GetProperty("senderName").GetString())));
        var customerView = await customer.GetJsonAsync<JsonElement>($"/api/complaints/{complaintId}");
        Assert.Equal(3, customerView.GetProperty("responses").GetArrayLength());

        // C9 the technician response is visible on the admin complaints page (admin detail)
        var adminDetail = await admin.GetJsonAsync<JsonElement>($"/api/admin/complaints/{complaintId}");
        var adminThread = adminDetail.GetProperty("complaint").GetProperty("responses").EnumerateArray().ToList();
        Assert.Contains(adminThread, r => r.GetProperty("senderRole").GetString() == "Technician" && r.GetProperty("content").GetString()!.Contains("ring road"));

        // C10 persisted + audited + notified
        var stored = await _factory.WithDbAsync(db => db.ComplaintResponses.CountAsync(r => r.ComplaintId == complaintId));
        Assert.Equal(3, stored);
        var logs = await admin.GetJsonAsync<JsonElement>("/api/admin/audit-logs?entityType=Complaint&pageSize=50");
        Assert.Contains(logs.GetProperty("items").EnumerateArray(), l => l.GetProperty("action").GetString() == "complaint.response");
        var customerNotifications = await customer.GetJsonAsync<JsonElement>("/api/notifications?pageSize=50");
        Assert.Contains(customerNotifications.GetProperty("items").EnumerateArray(), n => n.GetProperty("type").GetString() == "ComplaintResponseAdded");

        // C11 the list shows the last update moving forward with the thread
        var listed = (await technician.GetJsonAsync<JsonElement>("/api/complaints?pageSize=50")).GetProperty("items").EnumerateArray().Single(c => c.GetProperty("id").GetInt32() == complaintId);
        Assert.Equal(3, listed.GetProperty("responseCount").GetInt32());
        Assert.True(DateTime.Parse(listed.GetProperty("updatedAt").GetString()!) >= DateTime.Parse(listed.GetProperty("createdAt").GetString()!));

        // C12 once resolved by an administrator the thread is closed for everybody and the decision cannot be touched by the technician
        await (await admin.PostJsonAsync($"/api/admin/complaints/{complaintId}/resolve", new { action = "TECHNICIAN_PENALTY", note = "Warning issued after reviewing the call logs." })).ShouldBeAsync(200);
        await (await technician.PostJsonAsync($"/api/complaints/{complaintId}/responses", new { content = "Thank you for checking." })).ShouldBeAsync(422, "INVALID_STATE_TRANSITION");
        await (await customer.PostJsonAsync($"/api/complaints/{complaintId}/responses", new { content = "I disagree." })).ShouldBeAsync(422, "INVALID_STATE_TRANSITION");
        var final = await technician.GetJsonAsync<JsonElement>($"/api/complaints/{complaintId}");
        Assert.Equal("RESOLVED", final.GetProperty("status").GetString());
        Assert.Equal("TECHNICIAN_PENALTY", final.GetProperty("resolutionAction").GetString());
        Assert.False(final.GetProperty("technicianResponseRequired").GetBoolean());
    }
}
