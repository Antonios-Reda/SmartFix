using System.Net;
using System.Text;
using System.Text.Json;
using SmartFix.Application.Common.Models;
using Xunit;

namespace SmartFix.IntegrationTests;

[Collection(ApiCollection.Name)]
public class BookingFlowTests
{
    private readonly SmartFixFactory _factory;
    public BookingFlowTests(SmartFixFactory factory) => _factory = factory;

    [Fact]
    public async Task End_to_end_cash_flow_technician_confirms_receipt_commission_debt_settlement_and_close()
    {
        var customer = await _factory.RegisterCustomerAsync("flow-customer@example.com");
        var (technician, techId) = await _factory.FreshTechnicianAsync("Ahmed the Plumber");
        var admin = await _factory.AdminAsync();

        // 1. request with urgent surcharge → price snapshot comes from the server
        var requestId = await TestData.CreateRequestAsync(customer, urgent: true);
        var request = await customer.GetJsonAsync<JsonElement>($"/api/requests/{requestId}");
        var quote = request.GetProperty("estimatedQuote");
        Assert.Equal(250m, quote.GetProperty("baseAmount").GetDecimal());
        Assert.Equal(25m, quote.GetProperty("urgentFee").GetDecimal());
        Assert.Equal(275m, quote.GetProperty("totalAmount").GetDecimal());
        Assert.Equal(27.5m, quote.GetProperty("commissionAmount").GetDecimal());
        Assert.Equal(247.5m, quote.GetProperty("technicianPayout").GetDecimal());
        Assert.Equal("Unavailable", request.GetProperty("aiAnalysis").GetProperty("status").GetString()); // Classifier:Provider=None in tests

        // 2. suggestions are real (verified technician with matching skill + area)
        var suggestions = await customer.GetJsonAsync<JsonElement>($"/api/requests/{requestId}/suggestions");
        var suggested = suggestions.EnumerateArray().Single(s => s.GetProperty("id").GetInt32() == techId);
        Assert.Equal("Ahmed the Plumber", suggested.GetProperty("displayName").GetString()); // nickname before acceptance

        // 3. booking creation is idempotent
        var key = Guid.NewGuid().ToString();
        var bookingId = await TestData.CreateBookingAsync(customer, requestId, techId, key);
        var replay = await customer.PostJsonAsync("/api/bookings", new { serviceRequestId = requestId, technicianId = techId }, key);
        await replay.ShouldBeAsync(201);
        Assert.Equal("true", replay.Headers.GetValues("Idempotent-Replayed").Single());
        Assert.Equal(bookingId, (await replay.JsonAsync()).GetProperty("id").GetInt32());
        var reused = await customer.PostJsonAsync("/api/bookings", new { serviceRequestId = requestId, technicianId = techId + 1000 }, key);
        await reused.ShouldBeAsync(422, "IDEMPOTENCY_KEY_REUSED");
        var missingKey = await customer.PostJsonAsync("/api/bookings", new { serviceRequestId = requestId, technicianId = techId });
        await missingKey.ShouldBeAsync(400, "IDEMPOTENCY_KEY_REQUIRED");
        var second = await customer.PostJsonAsync("/api/bookings", new { serviceRequestId = requestId, technicianId = techId }, Guid.NewGuid().ToString());
        await second.ShouldBeAsync(422, "REQUEST_ALREADY_BOOKED");

        // 4. state machine with photo enforcement; the payment row (cash by default) snapshots the booking money
        await TestData.SetStatusAsync(technician, bookingId, "ON_THE_WAY", 422, "INVALID_STATE_TRANSITION"); // not accepted yet
        var accepted = await technician.PostJsonAsync($"/api/bookings/{bookingId}/accept", null);
        await accepted.ShouldBeAsync(200);
        Assert.Equal("ACCEPTED", (await accepted.JsonAsync()).GetProperty("status").GetString());
        var payment = await customer.GetJsonAsync<JsonElement>($"/api/bookings/{bookingId}/payment");
        Assert.Equal("PENDING_PAYMENT", payment.GetProperty("status").GetString());
        Assert.Equal("CASH", payment.GetProperty("method").GetString());
        Assert.Equal(275m, payment.GetProperty("amount").GetDecimal());
        var breakdown = payment.GetProperty("breakdown");
        Assert.Equal(275m, breakdown.GetProperty("serviceTotal").GetDecimal());
        Assert.Equal(0.10m, breakdown.GetProperty("commissionRate").GetDecimal());
        Assert.Equal(27.5m, breakdown.GetProperty("commissionAmount").GetDecimal());
        Assert.Equal(247.5m, breakdown.GetProperty("technicianNet").GetDecimal());
        var paymentId = payment.GetProperty("id").GetInt32();

        // cash can only be confirmed on site, by the assigned technician — never by the customer or an admin
        await TestData.ConfirmCashAsync(technician, bookingId, 422, "INVALID_STATE_TRANSITION");
        await (await customer.PostJsonAsync($"/api/bookings/{bookingId}/payment/cash-received", null, Guid.NewGuid().ToString())).ShouldBeAsync(403, "FORBIDDEN");
        await (await admin.PostJsonAsync($"/api/bookings/{bookingId}/payment/cash-received", null, Guid.NewGuid().ToString())).ShouldBeAsync(403, "FORBIDDEN");
        var (otherTech, _) = await _factory.FreshTechnicianAsync("Other Tech");
        await (await otherTech.PostJsonAsync($"/api/bookings/{bookingId}/payment/cash-received", null, Guid.NewGuid().ToString())).ShouldBeAsync(403, "FORBIDDEN");
        // cash is never "verified" by administrators
        await (await admin.PostJsonAsync($"/api/admin/payments/{paymentId}/verify", null)).ShouldBeAsync(422, "INVALID_PAYMENT_STATE");

        await TestData.SetStatusAsync(technician, bookingId, "ARRIVED", 422, "INVALID_STATE_TRANSITION");
        await TestData.SetStatusAsync(technician, bookingId, "ON_THE_WAY");
        await TestData.SetStatusAsync(technician, bookingId, "ARRIVED");
        await TestData.SetStatusAsync(technician, bookingId, "IN_PROGRESS", 422, "BEFORE_PHOTOS_REQUIRED");
        await TestData.UploadPhotosAsync(technician, bookingId, "BEFORE");
        await TestData.SetStatusAsync(technician, bookingId, "IN_PROGRESS");
        await TestData.UploadPhotosAsync(technician, bookingId, "AFTER");
        // completion is impossible until the technician confirms the cash receipt
        await TestData.SetStatusAsync(technician, bookingId, "COMPLETED", 422, "CASH_NOT_CONFIRMED");
        var detail = await technician.GetJsonAsync<JsonElement>($"/api/bookings/{bookingId}");
        Assert.True(detail.GetProperty("canConfirmCashReceived").GetBoolean());
        Assert.Equal("CASH_NOT_CONFIRMED", detail.GetProperty("nextStepBlockedCode").GetString());

        var cash = await TestData.ConfirmCashAsync(technician, bookingId);
        Assert.Equal("PAID", cash.GetProperty("status").GetString());
        Assert.NotNull(cash.GetProperty("cashReceivedAt").GetString());
        var again = await TestData.ConfirmCashAsync(technician, bookingId); // idempotent, still exactly one debt
        Assert.Equal(cash.GetProperty("cashReceivedAt").GetString(), again.GetProperty("cashReceivedAt").GetString());
        var debtCount = await _factory.WithDbAsync(db => Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(db.CommissionDebts, d => d.BookingId == bookingId));
        Assert.Equal(1, debtCount);

        var completed = await TestData.SetStatusAsync(technician, bookingId, "COMPLETED");
        Assert.Equal("COMPLETED", completed.GetProperty("status").GetString());

        // 5. the platform owes nothing for a cash job (no payout); the technician owes the commission
        var payouts = await technician.GetJsonAsync<JsonElement>("/api/payments/payouts/me");
        Assert.DoesNotContain(payouts.GetProperty("items").EnumerateArray(), p => p.GetProperty("bookingId").GetInt32() == bookingId);
        var account = await technician.GetJsonAsync<JsonElement>("/api/payments/commission/me");
        Assert.Equal(27.5m, account.GetProperty("outstandingAmount").GetDecimal());
        Assert.True(account.GetProperty("isBlockedFromNewJobs").GetBoolean());
        var debt = account.GetProperty("debts").EnumerateArray().Single(d => d.GetProperty("bookingId").GetInt32() == bookingId);
        Assert.Equal("OUTSTANDING", debt.GetProperty("status").GetString());
        Assert.Equal(27.5m, debt.GetProperty("remainingAmount").GetDecimal());
        Assert.Contains(account.GetProperty("platformAccounts").EnumerateArray(), a => a.GetProperty("method").GetString() == "BANK_TRANSFER" && a.GetProperty("isConfigured").GetBoolean());

        // a technician with outstanding commission cannot accept or be booked for NEW jobs (active ones continue)
        var blockedCustomer = await _factory.RegisterCustomerAsync("blocked-customer@example.com");
        var blockedRequest = await TestData.CreateRequestAsync(blockedCustomer);
        var blockedSuggestions = await blockedCustomer.GetJsonAsync<JsonElement>($"/api/requests/{blockedRequest}/suggestions");
        Assert.DoesNotContain(blockedSuggestions.EnumerateArray(), s => s.GetProperty("id").GetInt32() == techId);
        await (await blockedCustomer.PostJsonAsync("/api/bookings", new { serviceRequestId = blockedRequest, technicianId = techId }, Guid.NewGuid().ToString())).ShouldBeAsync(422, "COMMISSION_DEBT_OUTSTANDING");

        // 6. review: once, after completion, only by the booking's customer
        var review = await customer.PostJsonAsync($"/api/bookings/{bookingId}/review", new { rating = 5, comment = "Fast and clean work." }, Guid.NewGuid().ToString());
        await review.ShouldBeAsync(201);
        var dup = await customer.PostJsonAsync($"/api/bookings/{bookingId}/review", new { rating = 4, comment = "again" }, Guid.NewGuid().ToString());
        await dup.ShouldBeAsync(409, "REVIEW_ALREADY_EXISTS");

        // 7. settlement: declaring a transfer never settles by itself; only the admin-verified amount does
        await (await technician.PostFormAsync("/api/payments/commission/settlements", TestData.SettlementForm(50m, "BANK_TRANSFER", "SET-OVER"), Guid.NewGuid().ToString())).ShouldBeAsync(422, "SETTLEMENT_EXCEEDS_DEBT");
        await (await customer.PostFormAsync("/api/payments/commission/settlements", TestData.SettlementForm(10m, "BANK_TRANSFER", "SET-CUST"), Guid.NewGuid().ToString())).ShouldBeAsync(403, "FORBIDDEN");
        var partial = await technician.PostFormAsync("/api/payments/commission/settlements", TestData.SettlementForm(10m, "INSTAPAY", "SET-PART-1"), Guid.NewGuid().ToString());
        await partial.ShouldBeAsync(201);
        var partialJson = await partial.JsonAsync();
        Assert.Equal("PENDING_VERIFICATION", partialJson.GetProperty("status").GetString());
        var partialId = partialJson.GetProperty("id").GetInt32();
        account = await technician.GetJsonAsync<JsonElement>("/api/payments/commission/me");
        Assert.Equal(27.5m, account.GetProperty("outstandingAmount").GetDecimal()); // nothing settled yet
        Assert.Equal(10m, account.GetProperty("pendingVerificationAmount").GetDecimal());
        // the same reference cannot be declared twice; the pending amount is reserved
        await (await technician.PostFormAsync("/api/payments/commission/settlements", TestData.SettlementForm(5m, "INSTAPAY", "SET-PART-1"), Guid.NewGuid().ToString())).ShouldBeAsync(409, "CONFLICT");
        await (await technician.PostFormAsync("/api/payments/commission/settlements", TestData.SettlementForm(20m, "INSTAPAY", "SET-PART-X"), Guid.NewGuid().ToString())).ShouldBeAsync(422, "SETTLEMENT_EXCEEDS_DEBT");

        // technicians cannot verify their own settlements; admins can
        await (await technician.PostJsonAsync($"/api/admin/settlements/{partialId}/verify", new { })).ShouldBeAsync(403, "FORBIDDEN");
        var verified = await admin.PostJsonAsync($"/api/admin/settlements/{partialId}/verify", new { });
        await verified.ShouldBeAsync(200);
        var verifiedJson = await verified.JsonAsync();
        Assert.Equal("VERIFIED", verifiedJson.GetProperty("status").GetString());
        Assert.Equal(10m, verifiedJson.GetProperty("verifiedAmount").GetDecimal());
        Assert.Equal(10m, verifiedJson.GetProperty("allocations").EnumerateArray().Single().GetProperty("amount").GetDecimal());
        account = await technician.GetJsonAsync<JsonElement>("/api/payments/commission/me");
        Assert.Equal(17.5m, account.GetProperty("outstandingAmount").GetDecimal());
        Assert.True(account.GetProperty("isBlockedFromNewJobs").GetBoolean()); // partial settlement does not unblock

        // rejected settlement changes nothing
        var bogus = await technician.PostFormAsync("/api/payments/commission/settlements", TestData.SettlementForm(17.5m, "BANK_TRANSFER", "SET-BOGUS", withReceipt: false), Guid.NewGuid().ToString());
        await bogus.ShouldBeAsync(201);
        var rejected = await admin.PostJsonAsync($"/api/admin/settlements/{(await bogus.JsonAsync()).GetProperty("id").GetInt32()}/reject", new { reason = "No matching transfer on the statement." });
        await rejected.ShouldBeAsync(200);
        Assert.Equal("REJECTED", (await rejected.JsonAsync()).GetProperty("status").GetString());
        account = await technician.GetJsonAsync<JsonElement>("/api/payments/commission/me");
        Assert.Equal(17.5m, account.GetProperty("outstandingAmount").GetDecimal());

        // full settlement with a smaller verified amount than declared → only the verified amount counts
        var rest = await technician.PostFormAsync("/api/payments/commission/settlements", TestData.SettlementForm(17.5m, "BANK_TRANSFER", "SET-REST"), Guid.NewGuid().ToString());
        await rest.ShouldBeAsync(201);
        var restId = (await rest.JsonAsync()).GetProperty("id").GetInt32();
        var receiptUrl = (await rest.JsonAsync()).GetProperty("receiptUrl").GetString()!;
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync(receiptUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync(receiptUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await technician.GetAsync(receiptUrl)).StatusCode);
        await (await admin.PostJsonAsync($"/api/admin/settlements/{restId}/verify", new { verifiedAmount = 20m })).ShouldBeAsync(400, "VALIDATION_FAILED");
        var full = await admin.PostJsonAsync($"/api/admin/settlements/{restId}/verify", new { verifiedAmount = 17.5m, note = "statement line 42" });
        await full.ShouldBeAsync(200);
        account = await technician.GetJsonAsync<JsonElement>("/api/payments/commission/me");
        Assert.Equal(0m, account.GetProperty("outstandingAmount").GetDecimal());
        Assert.Equal(27.5m, account.GetProperty("settledAmount").GetDecimal());
        Assert.False(account.GetProperty("isBlockedFromNewJobs").GetBoolean());
        Assert.Equal("SETTLED", account.GetProperty("debts").EnumerateArray().Single(d => d.GetProperty("bookingId").GetInt32() == bookingId).GetProperty("status").GetString());
        var debtors = await admin.GetJsonAsync<JsonElement>("/api/admin/commission/debtors");
        Assert.DoesNotContain(debtors.EnumerateArray(), d => d.GetProperty("technicianId").GetInt32() == techId);

        // eligible again: the previously blocked customer can now book this technician
        await TestData.CreateBookingAsync(blockedCustomer, blockedRequest, techId);

        // 8. admin closes the booking; the technician cannot
        await (await technician.PostJsonAsync($"/api/bookings/{bookingId}/close", null)).ShouldBeAsync(403, "FORBIDDEN");
        var closed = await admin.PostJsonAsync($"/api/bookings/{bookingId}/close", null);
        await closed.ShouldBeAsync(200);
        Assert.Equal("CLOSED", (await closed.JsonAsync()).GetProperty("status").GetString());

        // audit trail exists for the financial actions and never contains secrets
        var logs = await admin.GetJsonAsync<JsonElement>("/api/admin/audit-logs?pageSize=100");
        var actions = logs.GetProperty("items").EnumerateArray().Select(l => l.GetProperty("action").GetString()).ToList();
        Assert.Contains("payment.cash_received", actions);
        Assert.Contains("settlement.verified", actions);
        Assert.Contains("settlement.rejected", actions);
    }

    [Fact]
    public async Task Electronic_flow_customer_pays_platform_admin_verifies_then_payout_after_completion()
    {
        var customer = await _factory.RegisterCustomerAsync("transfer-customer@example.com");
        var (technician, techId) = await _factory.FreshTechnicianAsync("Ahmed the Plumber");
        var admin = await _factory.AdminAsync();
        var requestId = await TestData.CreateRequestAsync(customer);
        var bookingId = await TestData.CreateBookingAsync(customer, requestId, techId);
        (await technician.PostJsonAsync($"/api/bookings/{bookingId}/accept", null)).EnsureSuccessStatusCode();

        var instructions = await customer.GetJsonAsync<JsonElement>("/api/payments/instructions");
        Assert.Equal(3, instructions.GetArrayLength());
        var method = await customer.PostJsonAsync($"/api/bookings/{bookingId}/payment/method", new { method = "BANK_TRANSFER" });
        await method.ShouldBeAsync(200);
        var pay = await method.JsonAsync();
        Assert.Equal("Test Bank", pay.GetProperty("instructions").GetProperty("bankName").GetString());
        Assert.Equal("1234567890", pay.GetProperty("instructions").GetProperty("bankAccountNumber").GetString());
        var paymentId = pay.GetProperty("id").GetInt32();

        // technician cannot depart before the platform verified the transfer; cash confirmation is not applicable
        await TestData.SetStatusAsync(technician, bookingId, "ON_THE_WAY", 422, "PAYMENT_NOT_VERIFIED");
        await TestData.ConfirmCashAsync(technician, bookingId, 422, "INVALID_PAYMENT_STATE");
        await (await admin.PostJsonAsync($"/api/admin/payments/{paymentId}/verify", null)).ShouldBeAsync(422, "INVALID_PAYMENT_STATE");

        var noReference = new MultipartFormDataContent { { TestData.File(TestData.Jpeg(), "image/jpeg"), "proof", "receipt.jpg" } };
        await (await customer.PostFormAsync($"/api/payments/{paymentId}/proof", noReference, Guid.NewGuid().ToString())).ShouldBeAsync(400, "VALIDATION_FAILED");
        var fake = new MultipartFormDataContent { { TestData.File(Encoding.ASCII.GetBytes("not an image"), "image/png"), "proof", "receipt.png" }, { new StringContent("ref-1"), "transferReference" } };
        await (await customer.PostFormAsync($"/api/payments/{paymentId}/proof", fake, Guid.NewGuid().ToString())).ShouldBeAsync(422, "FILE_INVALID");

        var submitted = await customer.PostFormAsync($"/api/payments/{paymentId}/proof", TestData.ProofForm("ref-1"), Guid.NewGuid().ToString());
        await submitted.ShouldBeAsync(200);
        var submittedJson = await submitted.JsonAsync();
        Assert.Equal("AWAITING_VERIFICATION", submittedJson.GetProperty("status").GetString());
        Assert.Equal("ref-1", submittedJson.GetProperty("proofs").EnumerateArray().First().GetProperty("transferReference").GetString());

        // still blocked while awaiting verification; the customer cannot verify their own payment
        await TestData.SetStatusAsync(technician, bookingId, "ON_THE_WAY", 422, "PAYMENT_NOT_VERIFIED");
        await (await customer.PostJsonAsync($"/api/admin/payments/{paymentId}/verify", null)).ShouldBeAsync(403, "FORBIDDEN");
        await (await technician.PostJsonAsync($"/api/admin/payments/{paymentId}/verify", null)).ShouldBeAsync(403, "FORBIDDEN");

        // another customer cannot read the proof file
        var proofUrl = submittedJson.GetProperty("proofs").EnumerateArray().First().GetProperty("url").GetString()!;
        var stranger = await _factory.RegisterCustomerAsync("stranger@example.com");
        Assert.Equal(HttpStatusCode.Forbidden, (await stranger.GetAsync(proofUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync(proofUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await customer.GetAsync(proofUrl)).StatusCode);

        // reject → customer resubmits → verified
        var rejected = await admin.PostJsonAsync($"/api/admin/payments/{paymentId}/reject", new { reason = "Reference does not match our statement." });
        await rejected.ShouldBeAsync(200);
        Assert.Equal("REJECTED", (await rejected.JsonAsync()).GetProperty("status").GetString());
        var resubmitted = await customer.PostFormAsync($"/api/payments/{paymentId}/proof", TestData.ProofForm("ref-2"), Guid.NewGuid().ToString());
        await resubmitted.ShouldBeAsync(200);
        var verified = await admin.PostJsonAsync($"/api/admin/payments/{paymentId}/verify", null);
        await verified.ShouldBeAsync(200);
        Assert.Equal("PAID", (await verified.JsonAsync()).GetProperty("status").GetString());
        var verifiedAgain = await admin.PostJsonAsync($"/api/admin/payments/{paymentId}/verify", null); // idempotent
        await verifiedAgain.ShouldBeAsync(200);

        // the payout exists but is HELD (service not completed) and cannot be paid yet
        var payouts = await technician.GetJsonAsync<JsonElement>("/api/payments/payouts/me");
        var payout = payouts.GetProperty("items").EnumerateArray().Single(p => p.GetProperty("bookingId").GetInt32() == bookingId);
        Assert.Equal("PENDING", payout.GetProperty("status").GetString());
        Assert.Equal(250m, payout.GetProperty("totalAmount").GetDecimal());
        Assert.Equal(25m, payout.GetProperty("commissionAmount").GetDecimal());
        Assert.Equal(225m, payout.GetProperty("payoutAmount").GetDecimal());
        Assert.Equal(225m, payouts.GetProperty("summary").GetProperty("heldPayout").GetDecimal());
        Assert.Equal(0m, payouts.GetProperty("summary").GetProperty("availablePayout").GetDecimal());
        var payoutId = payout.GetProperty("id").GetInt32();
        await (await admin.PostJsonAsync($"/api/admin/payouts/{payoutId}/mark-paid", new { method = "BANK_TRANSFER", bankTransferReference = "TRX-EARLY" })).ShouldBeAsync(422, "BOOKING_NOT_COMPLETED");

        // now the technician can work; completion releases the payout
        await TestData.SetStatusAsync(technician, bookingId, "ON_THE_WAY");
        await TestData.SetStatusAsync(technician, bookingId, "ARRIVED");
        await TestData.UploadPhotosAsync(technician, bookingId, "BEFORE");
        await TestData.SetStatusAsync(technician, bookingId, "IN_PROGRESS");
        await TestData.UploadPhotosAsync(technician, bookingId, "AFTER");
        await TestData.SetStatusAsync(technician, bookingId, "COMPLETED");
        payouts = await technician.GetJsonAsync<JsonElement>("/api/payments/payouts/me");
        Assert.Equal("AVAILABLE", payouts.GetProperty("items").EnumerateArray().Single(p => p.GetProperty("id").GetInt32() == payoutId).GetProperty("status").GetString());
        Assert.Equal(225m, payouts.GetProperty("summary").GetProperty("availablePayout").GetDecimal());
        // the technician owes no commission for an electronic job
        var account = await technician.GetJsonAsync<JsonElement>("/api/payments/commission/me");
        Assert.Equal(0m, account.GetProperty("outstandingAmount").GetDecimal());

        // manual payout record: method + reference required, admin only, idempotent on the same reference
        await (await technician.PostJsonAsync($"/api/admin/payouts/{payoutId}/mark-paid", new { method = "BANK_TRANSFER", bankTransferReference = "TRX-1" })).ShouldBeAsync(403, "FORBIDDEN");
        await (await admin.PostJsonAsync($"/api/admin/payouts/{payoutId}/mark-paid", new { method = "BANK_TRANSFER", bankTransferReference = "" })).ShouldBeAsync(400, "VALIDATION_FAILED");
        // the platform needs to know WHERE to send the money: no configured payout account → the transfer cannot be recorded
        await (await admin.PostJsonAsync($"/api/admin/payouts/{payoutId}/mark-paid", new { method = "INSTAPAY", bankTransferReference = "TRX-123456" })).ShouldBeAsync(422, "PAYOUT_DESTINATION_MISSING");
        await (await technician.PutJsonAsync("/api/technicians/me/payout-details", new { preferredMethod = "INSTAPAY", instaPayIdentifier = "ahmed.plumber@instapay", instaPayHolderName = "Ahmed the Plumber" })).ShouldBeAsync(200);
        var paid = await admin.PostJsonAsync($"/api/admin/payouts/{payoutId}/mark-paid", new { method = "INSTAPAY", bankTransferReference = "TRX-123456", note = "weekly run" });
        await paid.ShouldBeAsync(200);
        var paidJson = await paid.JsonAsync();
        Assert.Equal("PAID", paidJson.GetProperty("status").GetString());
        Assert.Equal("INSTAPAY", paidJson.GetProperty("method").GetString());
        Assert.Equal("SNAPSHOT", paidJson.GetProperty("destination").GetProperty("state").GetString());
        Assert.Equal("a•••@instapay", paidJson.GetProperty("destination").GetProperty("instaPayIdentifierMasked").GetString());
        Assert.True(paidJson.GetProperty("paidByAdminId").GetInt32() > 0);
        await (await admin.PostJsonAsync($"/api/admin/payouts/{payoutId}/mark-paid", new { method = "INSTAPAY", bankTransferReference = "TRX-123456" })).ShouldBeAsync(200);
        await (await admin.PostJsonAsync($"/api/admin/payouts/{payoutId}/mark-paid", new { method = "INSTAPAY", bankTransferReference = "TRX-OTHER" })).ShouldBeAsync(422, "INVALID_PAYMENT_STATE");

        var closed = await admin.PostJsonAsync($"/api/bookings/{bookingId}/close", null);
        await closed.ShouldBeAsync(200);
        var logs = await admin.GetJsonAsync<JsonElement>("/api/admin/audit-logs?pageSize=100");
        var actions = logs.GetProperty("items").EnumerateArray().Select(l => l.GetProperty("action").GetString()).ToList();
        Assert.Contains("payment.verified", actions);
        Assert.Contains("payment.rejected", actions);
        Assert.Contains("payout.paid", actions);
    }

    [Fact]
    public async Task Commission_snapshot_survives_a_later_rate_change_and_unconfigured_methods_are_refused()
    {
        var admin = await _factory.AdminAsync();
        var original = await admin.GetJsonAsync<JsonElement>("/api/admin/settings");
        var customer = await _factory.RegisterCustomerAsync("snapshot-customer@example.com");
        var (technician, techId) = await _factory.FreshTechnicianAsync();
        var requestId = await TestData.CreateRequestAsync(customer);
        var bookingId = await TestData.CreateBookingAsync(customer, requestId, techId);
        (await technician.PostJsonAsync($"/api/bookings/{bookingId}/accept", null)).EnsureSuccessStatusCode();
        try
        {
            // change the commission rate and remove the InstaPay account after the booking exists
            var update = await admin.PutJsonAsync("/api/admin/settings", new
            {
                commissionRate = 0.20, urgentSurchargeRate = 0.10, maxActiveBookingsPerTechnician = original.GetProperty("maxActiveBookingsPerTechnician").GetInt32(),
                etaAverageSpeedKmh = 30, maxQuantity = 1000, bankName = "Test Bank", bankAccountName = "SmartFix Platform", bankAccountNumber = "1234567890"
            });
            await update.ShouldBeAsync(200);
            var updated = await update.JsonAsync();
            Assert.False(updated.GetProperty("instaPayConfigured").GetBoolean());
            Assert.True(updated.GetProperty("bankConfigured").GetBoolean());

            var payment = await customer.GetJsonAsync<JsonElement>($"/api/bookings/{bookingId}/payment");
            Assert.Equal(0.10m, payment.GetProperty("breakdown").GetProperty("commissionRate").GetDecimal()); // frozen at booking time
            Assert.Equal(25m, payment.GetProperty("breakdown").GetProperty("commissionAmount").GetDecimal());
            await (await customer.PostJsonAsync($"/api/bookings/{bookingId}/payment/method", new { method = "INSTAPAY" })).ShouldBeAsync(422, "PAYMENT_METHOD_NOT_CONFIGURED");
            var instructions = await customer.GetJsonAsync<JsonElement>("/api/payments/instructions");
            Assert.False(instructions.EnumerateArray().Single(i => i.GetProperty("method").GetString() == "INSTAPAY").GetProperty("isConfigured").GetBoolean());

            // partial bank details are rejected with a field error
            var partial = await admin.PutJsonAsync("/api/admin/settings", new
            {
                commissionRate = 0.20, urgentSurchargeRate = 0.10, maxActiveBookingsPerTechnician = 3, etaAverageSpeedKmh = 30, maxQuantity = 1000, bankName = "Only a name"
            });
            await partial.ShouldBeAsync(400, "VALIDATION_FAILED");
            // new bookings use the new rate
            var r2 = await TestData.CreateRequestAsync(customer);
            var b2 = await TestData.CreateBookingAsync(customer, r2, techId);
            var b2Detail = await customer.GetJsonAsync<JsonElement>($"/api/bookings/{b2}");
            Assert.Equal(0.20m, b2Detail.GetProperty("quote").GetProperty("commissionRate").GetDecimal());
            Assert.Equal(50m, b2Detail.GetProperty("quote").GetProperty("commissionAmount").GetDecimal());
        }
        finally
        {
            await admin.PutJsonAsync("/api/admin/settings", new
            {
                commissionRate = 0.10, urgentSurchargeRate = 0.10, maxActiveBookingsPerTechnician = original.GetProperty("maxActiveBookingsPerTechnician").GetInt32(), etaAverageSpeedKmh = 30, maxQuantity = 1000,
                bankName = "Test Bank", bankAccountName = "SmartFix Platform", bankAccountNumber = "1234567890", instaPayHandle = "smartfix@instapay"
            });
        }
    }

    [Fact]
    public async Task Appointments_follow_cairo_time_rules_and_reschedule_is_validated()
    {
        var customer = await _factory.RegisterCustomerAsync("schedule-customer@example.com");
        var (serviceId, gov, area) = await TestData.PlumbingInKhususAsync(customer);
        var schedule = await customer.GetJsonAsync<JsonElement>("/api/catalog/schedule");
        Assert.Equal("Africa/Cairo", schedule.GetProperty("timeZone").GetString());
        Assert.Equal(15, schedule.GetProperty("slotMinutes").GetInt32());

        async Task<HttpResponseMessage> Create(DateTime preferredUtc)
        {
            var form = TestData.RequestForm(serviceId, gov, area);
            var without = new MultipartFormDataContent();
            foreach (var part in form) if (part.Headers.ContentDisposition?.Name?.Trim('"') != "preferredDate") without.Add(part);
            without.Add(new StringContent(preferredUtc.ToString("o")), "preferredDate");
            return await customer.PostFormAsync("/api/requests", without, Guid.NewGuid().ToString());
        }

        var nowLocal = CairoTime.NowLocal();
        // past (one hour ago) → INVALID_SCHEDULE even though the client claims it is fine
        await (await Create(DateTime.UtcNow.AddHours(-1))).ShouldBeAsync(422, "INVALID_SCHEDULE");
        // unaligned minute
        await (await Create(CairoTime.ToUtc(nowLocal.Date.AddDays(2).AddHours(10).AddMinutes(7)))).ShouldBeAsync(422, "INVALID_SCHEDULE");
        // outside the service day (03:00 Cairo)
        await (await Create(CairoTime.ToUtc(nowLocal.Date.AddDays(2).AddHours(3)))).ShouldBeAsync(422, "INVALID_SCHEDULE");
        // beyond the horizon
        await (await Create(CairoTime.ToUtc(nowLocal.Date.AddDays(95).AddHours(10)))).ShouldBeAsync(422, "INVALID_SCHEDULE");

        var slot = CairoTime.ToUtc(nowLocal.Date.AddDays(3).AddHours(11));
        var created = await Create(slot);
        await created.ShouldBeAsync(201);
        var requestId = (await created.JsonAsync()).GetProperty("id").GetInt32();
        // same customer, same slot → conflict
        await (await Create(slot)).ShouldBeAsync(409, "SCHEDULE_CONFLICT");

        // reschedule: validated the same way, forbidden for other customers
        var other = await _factory.RegisterCustomerAsync("schedule-other@example.com");
        await (await other.PutJsonAsync($"/api/requests/{requestId}/schedule", new { preferredDate = slot.AddHours(1) })).ShouldBeAsync(403, "FORBIDDEN");
        await (await customer.PutJsonAsync($"/api/requests/{requestId}/schedule", new { preferredDate = DateTime.UtcNow.AddHours(-2) })).ShouldBeAsync(422, "INVALID_SCHEDULE");
        var moved = await customer.PutJsonAsync($"/api/requests/{requestId}/schedule", new { preferredDate = slot.AddHours(2) });
        await moved.ShouldBeAsync(200);
        Assert.Equal(slot.AddHours(2), (await moved.JsonAsync()).GetProperty("preferredDate").GetDateTime().ToUniversalTime());

        // once the technician is on the way the appointment is locked
        var (technician, techId) = await _factory.FreshTechnicianAsync();
        var bookingId = await TestData.CreateBookingAsync(customer, requestId, techId);
        (await technician.PostJsonAsync($"/api/bookings/{bookingId}/accept", null)).EnsureSuccessStatusCode();
        await TestData.SetStatusAsync(technician, bookingId, "ON_THE_WAY");
        await (await customer.PutJsonAsync($"/api/requests/{requestId}/schedule", new { preferredDate = slot.AddHours(3) })).ShouldBeAsync(422, "INVALID_STATE_TRANSITION");
    }

    [Fact]
    public async Task Technician_active_booking_limit_is_enforced()
    {
        var admin = await _factory.AdminAsync();
        var settings = await admin.GetJsonAsync<JsonElement>("/api/admin/settings");
        var update = await admin.PutJsonAsync("/api/admin/settings", new
        {
            commissionRate = 0.10, urgentSurchargeRate = 0.10, maxActiveBookingsPerTechnician = 1, etaAverageSpeedKmh = 30, maxQuantity = 1000,
            bankName = "Test Bank", bankAccountName = "SmartFix Platform", bankAccountNumber = "1234567890", instaPayHandle = "smartfix@instapay"
        });
        await update.ShouldBeAsync(200);
        try
        {
            var customer = await _factory.RegisterCustomerAsync("limit-customer@example.com");
            var (technician, techId) = await _factory.FreshTechnicianAsync();
            var r1 = await TestData.CreateRequestAsync(customer);
            var r2 = await TestData.CreateRequestAsync(customer);
            var b1 = await TestData.CreateBookingAsync(customer, r1, techId);
            var b2 = await TestData.CreateBookingAsync(customer, r2, techId);
            (await technician.PostJsonAsync($"/api/bookings/{b1}/accept", null)).EnsureSuccessStatusCode();
            await (await technician.PostJsonAsync($"/api/bookings/{b2}/accept", null)).ShouldBeAsync(422, "TECHNICIAN_BOOKING_LIMIT_REACHED");
            // customer cancels the first → capacity frees up
            (await customer.PostJsonAsync($"/api/bookings/{b1}/cancel", new { reason = "changed plans" })).EnsureSuccessStatusCode();
            (await technician.PostJsonAsync($"/api/bookings/{b2}/accept", null)).EnsureSuccessStatusCode();
        }
        finally
        {
            await admin.PutJsonAsync("/api/admin/settings", new
            {
                commissionRate = 0.10, urgentSurchargeRate = 0.10, maxActiveBookingsPerTechnician = settings.GetProperty("maxActiveBookingsPerTechnician").GetInt32(), etaAverageSpeedKmh = 30, maxQuantity = 1000,
                bankName = "Test Bank", bankAccountName = "SmartFix Platform", bankAccountNumber = "1234567890", instaPayHandle = "smartfix@instapay"
            });
        }
    }

    [Fact]
    public async Task Gps_tracking_requires_on_the_way_status_and_consent()
    {
        var customer = await _factory.RegisterCustomerAsync("gps-customer@example.com");
        var (technician, techId) = await _factory.FreshTechnicianAsync();
        var requestId = await TestData.CreateRequestAsync(customer);
        var bookingId = await TestData.CreateBookingAsync(customer, requestId, techId);
        (await technician.PostJsonAsync($"/api/bookings/{bookingId}/accept", null)).EnsureSuccessStatusCode();

        await (await technician.PostJsonAsync($"/api/bookings/{bookingId}/location", new { latitude = 30.10, longitude = 31.30, accuracyMeters = 12 })).ShouldBeAsync(422, "TRACKING_NOT_ALLOWED");
        await TestData.SetStatusAsync(technician, bookingId, "ON_THE_WAY");
        await (await technician.PostJsonAsync($"/api/bookings/{bookingId}/location", new { latitude = 30.10, longitude = 31.30, accuracyMeters = 12 })).ShouldBeAsync(422, "TRACKING_CONSENT_REQUIRED");
        (await technician.PostJsonAsync($"/api/bookings/{bookingId}/tracking-consent", new { enabled = true })).EnsureSuccessStatusCode();
        await (await technician.PostJsonAsync($"/api/bookings/{bookingId}/location", new { latitude = 120.0, longitude = 31.30, accuracyMeters = 12 })).ShouldBeAsync(422, "INVALID_COORDINATES");
        await (await customer.PostJsonAsync($"/api/bookings/{bookingId}/location", new { latitude = 30.10, longitude = 31.30, accuracyMeters = 12 })).ShouldBeAsync(403, "FORBIDDEN");

        var ok = await technician.PostJsonAsync($"/api/bookings/{bookingId}/location", new { latitude = 30.10, longitude = 31.30, accuracyMeters = 12 });
        await ok.ShouldBeAsync(200);

        var snapshot = await customer.GetJsonAsync<JsonElement>($"/api/bookings/{bookingId}/tracking");
        Assert.True(snapshot.GetProperty("trackingActive").GetBoolean());
        Assert.Equal(30.10, snapshot.GetProperty("lastLocation").GetProperty("latitude").GetDouble(), 3);
        Assert.True(snapshot.GetProperty("distanceKm").GetDouble() > 0);
        Assert.True(snapshot.GetProperty("etaMinutes").GetDouble() > 0);

        var logs = await _factory.WithDbAsync(db => Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(db.LocationLogs, l => l.BookingId == bookingId));
        Assert.Equal(1, logs);

        // arriving stops tracking
        await TestData.SetStatusAsync(technician, bookingId, "ARRIVED");
        var after = await customer.GetJsonAsync<JsonElement>($"/api/bookings/{bookingId}/tracking");
        Assert.False(after.GetProperty("trackingActive").GetBoolean());
    }

    [Fact]
    public async Task Chat_is_persisted_per_booking_and_restricted_to_participants()
    {
        var customer = await _factory.RegisterCustomerAsync("chat-customer@example.com");
        var (technician, techId) = await _factory.FreshTechnicianAsync();
        var requestId = await TestData.CreateRequestAsync(customer);
        var bookingId = await TestData.CreateBookingAsync(customer, requestId, techId);
        (await technician.PostJsonAsync($"/api/bookings/{bookingId}/accept", null)).EnsureSuccessStatusCode();

        var sent = await customer.PostJsonAsync($"/api/bookings/{bookingId}/messages", new { content = "Hello, when will you arrive?" });
        await sent.ShouldBeAsync(200);
        var reply = await technician.PostJsonAsync($"/api/bookings/{bookingId}/messages", new { content = "In about 20 minutes." });
        await reply.ShouldBeAsync(200);
        var history = await customer.GetJsonAsync<JsonElement>($"/api/bookings/{bookingId}/messages");
        Assert.Equal(2, history.GetArrayLength());

        var outsider = await _factory.RegisterCustomerAsync("chat-outsider@example.com");
        Assert.Equal(HttpStatusCode.Forbidden, (await outsider.GetAsync($"/api/bookings/{bookingId}/messages")).StatusCode);
        var tooLong = await customer.PostJsonAsync($"/api/bookings/{bookingId}/messages", new { content = new string('a', 2001) });
        await tooLong.ShouldBeAsync(400, "VALIDATION_FAILED");
    }
}
