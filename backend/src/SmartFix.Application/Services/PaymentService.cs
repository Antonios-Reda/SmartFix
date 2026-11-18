using Microsoft.EntityFrameworkCore;
using SmartFix.Application.Common.Interfaces;
using SmartFix.Application.Common.Models;
using SmartFix.Application.Common.Persistence;
using SmartFix.Application.DTOs;
using SmartFix.Domain.Entities;
using SmartFix.Domain.Enums;
using SmartFix.Domain.Exceptions;
using SmartFix.Domain.Services;

namespace SmartFix.Application.Services;

/// <summary>
/// Customer payment workflow. Money direction depends on the method:
///   Cash:          customer → technician. The assigned technician confirms the receipt (creates the commission debt).
///   Bank/InstaPay: customer → platform.  The customer submits the transfer reference, an administrator verifies it.
/// All amounts come from the booking's frozen financial snapshot; nothing is computed from client input.
/// </summary>
public class PaymentService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUser _user;
    private readonly IPlatformSettingsProvider _settings;
    private readonly IUploadProcessor _uploads;
    private readonly NotificationService _notifications;
    private readonly IAuditLogger _audit;
    private readonly IEnumerable<IPaymentProvider> _providers;
    private readonly PayoutService _earnings;

    public PaymentService(IAppDbContext db, ICurrentUser user, IPlatformSettingsProvider settings, IUploadProcessor uploads,
        NotificationService notifications, IAuditLogger audit, IEnumerable<IPaymentProvider> providers, PayoutService earnings)
    {
        _db = db;
        _user = user;
        _settings = settings;
        _uploads = uploads;
        _notifications = notifications;
        _audit = audit;
        _providers = providers;
        _earnings = earnings;
    }

    // ---------------------------------------------------------------- instructions

    public static PaymentInstructionsDto BuildInstructions(PaymentMethod method, PlatformSettingsSnapshot s) => method switch
    {
        PaymentMethod.BANK_TRANSFER => new PaymentInstructionsDto(method, true, s.BankConfigured, s.BankName, s.BankAccountName, s.BankAccountNumber, s.BankIban, s.BankInstructions, null, null, null, null),
        PaymentMethod.INSTAPAY => new PaymentInstructionsDto(method, true, s.InstaPayConfigured, null, null, null, null, null, s.InstaPayHandle, s.InstaPayMobile, s.InstaPayAccountName ?? s.BankAccountName, s.InstaPayInstructions),
        _ => new PaymentInstructionsDto(method, false, true, null, null, null, null, null, null, null, null, null)
    };

    public static PaymentBreakdownDto Breakdown(Booking b) => new(b.TotalAmount, b.CommissionRate, b.CommissionAmount, b.TechnicianPayout, b.Currency);

    public static PaymentDto ToDto(Payment p, PaymentInstructionsDto? instructions) => p.ToDto(instructions);

    public async Task<PaymentInstructionsDto> GetInstructionsAsync(PaymentMethod method, CancellationToken ct = default) =>
        BuildInstructions(method, await _settings.GetAsync(ct));

    public async Task<IReadOnlyList<PaymentInstructionsDto>> GetAllInstructionsAsync(CancellationToken ct = default)
    {
        var s = await _settings.GetAsync(ct);
        return new[] { BuildInstructions(PaymentMethod.CASH, s), BuildInstructions(PaymentMethod.BANK_TRANSFER, s), BuildInstructions(PaymentMethod.INSTAPAY, s) };
    }

    public async Task<PaymentDto> GetForBookingAsync(int bookingId, CancellationToken ct = default)
    {
        var p = await LoadByBookingAsync(bookingId, ct);
        EnsureParty(p.Booking);
        return ToDto(p, await InstructionsForAsync(p, ct));
    }

    // ---------------------------------------------------------------- customer

    public async Task<PaymentDto> SelectMethodAsync(int bookingId, PaymentMethod method, CancellationToken ct = default)
    {
        if (!Enum.IsDefined(method)) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "Invalid payment method.");
        var p = await LoadByBookingAsync(bookingId, ct);
        if (_user.Role != UserRole.Customer || p.Booking.CustomerId != _user.Id) throw new ForbiddenException();
        PaymentStateMachine.EnsureMethodChange(p.Booking.Status, p.Status);

        var settings = await _settings.GetAsync(ct);
        if (method == PaymentMethod.BANK_TRANSFER && !settings.BankConfigured)
            throw new BusinessRuleException(ErrorCodes.PaymentMethodNotConfigured, "Bank transfers are not available until the platform configures its bank account.");
        if (method == PaymentMethod.INSTAPAY && !settings.InstaPayConfigured)
            throw new BusinessRuleException(ErrorCodes.PaymentMethodNotConfigured, "InstaPay is not available until the platform configures its InstaPay account.");

        var provider = _providers.FirstOrDefault(x => x.Supports(method))
                       ?? throw new BusinessRuleException(ErrorCodes.InvalidPaymentState, "No payment provider supports this method.");
        var init = await provider.InitiateAsync(method, p.Amount, p.Currency, ct);
        if (p.Method != method)
        {
            p.Method = method;
            p.ProviderName = init.Provider;
            // A rejected electronic proof is irrelevant once the customer switches to cash (and vice versa).
            p.Status = PaymentStatus.PENDING_PAYMENT;
            p.RejectionReason = null;
            p.RejectedAt = null;
            p.RejectedByAdminId = null;
            p.UpdatedAt = DateTime.UtcNow;
            await SaveAsync(ct);
        }
        return ToDto(p, BuildInstructions(method, settings));
    }

    /// <summary>Electronic methods: the customer declares the transfer (reference + receipt). Nothing is marked paid here.</summary>
    public async Task<PaymentDto> SubmitProofAsync(int paymentId, UploadedFile file, SubmitPaymentProofRequest request, CancellationToken ct = default)
    {
        var p = await LoadAsync(paymentId, ct);
        if (_user.Role != UserRole.Customer || p.Booking.CustomerId != _user.Id) throw new ForbiddenException();
        PaymentStateMachine.EnsureProofSubmission(p.Method, p.Status, p.Booking.Status);
        if (string.IsNullOrWhiteSpace(request.TransferReference))
            throw new ValidationFailedException(new Dictionary<string, string[]> { ["transferReference"] = new[] { "REQUIRED" } });

        var stored = await _uploads.ProcessDocumentAsync(file.Content, file.FileName, file.Length, "payment-proofs", ct);
        foreach (var old in p.Proofs) old.IsSuperseded = true;
        p.Proofs.Add(new PaymentProof
        {
            StoragePath = stored.StoragePath, ContentType = stored.ContentType, SizeBytes = stored.SizeBytes, OriginalFileName = stored.SafeFileName,
            Note = Trim(request.Note, 500), TransferReference = Trim(request.TransferReference, 100)
        });
        p.ProviderReference = Trim(request.TransferReference, 100);
        p.Status = PaymentStatus.AWAITING_VERIFICATION;
        p.RejectionReason = null;
        p.RejectedAt = null;
        p.RejectedByAdminId = null;
        p.UpdatedAt = DateTime.UtcNow;
        await SaveAsync(ct);
        await _notifications.NotifyAdminsAsync(NotificationType.PaymentProofSubmitted, "Payment", p.Id, new { paymentId = p.Id, bookingId = p.BookingId, amount = p.Amount, currency = p.Currency, method = p.Method.ToString() }, ct);
        return ToDto(p, await InstructionsForAsync(p, ct));
    }

    // ---------------------------------------------------------------- technician

    /// <summary>
    /// Cash: the assigned technician confirms the cash was received. Atomically marks the payment PAID and records the
    /// commission debt (exactly one per booking — a retry returns the existing state instead of a second debt).
    /// </summary>
    public async Task<PaymentDto> ConfirmCashReceivedAsync(int bookingId, CancellationToken ct = default)
    {
        if (_user.Role != UserRole.Technician) throw new ForbiddenException();
        var p = await _db.ExecuteInTransactionAsync(async token =>
        {
            var payment = await LoadByBookingAsync(bookingId, token);
            if (payment.Booking.TechnicianId != _user.Id) throw new ForbiddenException();
            if (payment.Method == PaymentMethod.CASH && payment.Status == PaymentStatus.PAID && payment.CashReceivedAt is not null)
                return payment; // idempotent retry

            PaymentStateMachine.EnsureCashReceipt(payment.Method, payment.Status, payment.Booking.Status);
            var now = DateTime.UtcNow;
            payment.Status = PaymentStatus.PAID;
            payment.CashReceivedAt = now;
            payment.CashReceivedByTechnicianId = _user.Id;
            payment.ProviderReference = null;
            payment.UpdatedAt = now;

            if (!await _db.CommissionDebts.AnyAsync(d => d.BookingId == payment.BookingId, token))
            {
                _db.CommissionDebts.Add(new CommissionDebt
                {
                    BookingId = payment.BookingId, TechnicianId = payment.Booking.TechnicianId, PaymentId = payment.Id,
                    Amount = CommissionLedger.Round(payment.Booking.CommissionAmount), SettledAmount = 0m, Currency = payment.Currency,
                    Status = payment.Booking.CommissionAmount > 0m ? CommissionDebtStatus.OUTSTANDING : CommissionDebtStatus.SETTLED,
                    SettledAt = payment.Booking.CommissionAmount > 0m ? null : now, CreatedAt = now, UpdatedAt = now
                });
            }
            await SaveAsync(token);
            await _audit.LogAsync("payment.cash_received", "Payment", payment.Id,
                new { bookingId = payment.BookingId, technicianId = _user.Id, amount = payment.Amount, commission = payment.Booking.CommissionAmount, currency = payment.Currency }, token);
            await _db.SaveChangesAsync(token);
            return payment;
        }, ct);

        await _notifications.NotifyAsync(UserRole.Customer, p.Booking.CustomerId, NotificationType.CashReceivedConfirmed, "Booking", p.BookingId, new { bookingId = p.BookingId, amount = p.Amount, currency = p.Currency }, ct);
        return ToDto(p, null);
    }

    // ---------------------------------------------------------------- admin

    public async Task<PagedResult<AdminPaymentListItemDto>> AdminListAsync(PaymentStatus[]? statuses, PaymentMethod? method, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var q = _db.Payments.AsNoTracking().Include(p => p.Booking).ThenInclude(b => b.Customer).Include(p => p.Booking).ThenInclude(b => b.Technician).Include(p => p.Proofs).AsQueryable();
        if (statuses is { Length: > 0 }) q = q.Where(p => statuses.Contains(p.Status));
        if (method is not null) q = q.Where(p => p.Method == method);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            q = q.Where(p => p.Booking.Customer.FullName.Contains(s) || p.Booking.Technician.FullName.Contains(s) || p.BookingId.ToString() == s || p.Id.ToString() == s || (p.ProviderReference != null && p.ProviderReference.Contains(s)));
        }
        return await q.OrderBy(p => p.Status == PaymentStatus.AWAITING_VERIFICATION ? 0 : 1).ThenByDescending(p => p.UpdatedAt)
            .Select(p => new AdminPaymentListItemDto(p.Id, p.BookingId, p.Method, p.Status, p.Amount, p.Currency, p.Booking.Customer.FullName, p.Booking.Technician.FullName,
                p.Booking.ServiceNameAr, p.Booking.ServiceNameEn, p.Proofs.Count, p.UpdatedAt, p.CreatedAt))
            .ToPagedResultAsync(page, pageSize, ct);
    }

    public async Task<PaymentDto> AdminGetAsync(int paymentId, CancellationToken ct = default)
    {
        if (_user.Role != UserRole.Admin) throw new ForbiddenException();
        var p = await LoadAsync(paymentId, ct);
        return ToDto(p, await InstructionsForAsync(p, ct));
    }

    /// <summary>Electronic methods: an administrator confirms the platform received the transfer. Creates the payout record (held until completion).</summary>
    public async Task<PaymentDto> AdminVerifyAsync(int paymentId, CancellationToken ct = default)
    {
        if (_user.Role != UserRole.Admin) throw new ForbiddenException();
        var p = await _db.ExecuteInTransactionAsync(async token =>
        {
            var payment = await LoadAsync(paymentId, token);
            if (payment.Status == PaymentStatus.PAID && payment.ConfirmedAt is not null) return payment; // idempotent retry
            PaymentStateMachine.EnsureAdminReview(payment.Method, payment.Status);
            var now = DateTime.UtcNow;
            payment.Status = PaymentStatus.PAID;
            payment.ConfirmedAt = now;
            payment.ConfirmedByAdminId = _user.Id;
            payment.UpdatedAt = now;
            await SaveAsync(token);
            await _earnings.SyncPayoutAsync(payment.Booking, payment, token);
            await _audit.LogAsync("payment.verified", "Payment", payment.Id, new { bookingId = payment.BookingId, amount = payment.Amount, currency = payment.Currency, method = payment.Method.ToString(), reference = payment.ProviderReference }, token);
            await _db.SaveChangesAsync(token);
            return payment;
        }, ct);

        var data = new { paymentId = p.Id, bookingId = p.BookingId, amount = p.Amount, currency = p.Currency };
        await _notifications.NotifyAsync(UserRole.Customer, p.Booking.CustomerId, NotificationType.PaymentConfirmed, "Booking", p.BookingId, data, ct);
        await _notifications.NotifyAsync(UserRole.Technician, p.Booking.TechnicianId, NotificationType.PaymentConfirmed, "Booking", p.BookingId, data, ct);
        return ToDto(p, null);
    }

    public async Task<PaymentDto> AdminRejectAsync(int paymentId, string reason, CancellationToken ct = default)
    {
        if (_user.Role != UserRole.Admin) throw new ForbiddenException();
        if (string.IsNullOrWhiteSpace(reason)) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "A rejection reason is required.");
        var p = await LoadAsync(paymentId, ct);
        PaymentStateMachine.EnsureAdminReview(p.Method, p.Status);
        p.Status = PaymentStatus.REJECTED;
        p.RejectedAt = DateTime.UtcNow;
        p.RejectedByAdminId = _user.Id;
        p.RejectionReason = Trim(reason, 500);
        p.UpdatedAt = DateTime.UtcNow;
        await SaveAsync(ct);
        await _audit.LogAsync("payment.rejected", "Payment", p.Id, new { bookingId = p.BookingId, reason = p.RejectionReason, reference = p.ProviderReference }, ct);
        await _notifications.NotifyAsync(UserRole.Customer, p.Booking.CustomerId, NotificationType.PaymentRejected, "Booking", p.BookingId, new { paymentId = p.Id, bookingId = p.BookingId, reason = p.RejectionReason }, ct);
        return ToDto(p, await InstructionsForAsync(p, ct));
    }

    // ---------------------------------------------------------------- helpers

    private async Task<PaymentInstructionsDto?> InstructionsForAsync(Payment p, CancellationToken ct) =>
        p.Status == PaymentStatus.PAID ? null : BuildInstructions(p.Method, await _settings.GetAsync(ct));

    private async Task<Payment> LoadAsync(int id, CancellationToken ct) =>
        await _db.Payments.Include(p => p.Proofs).Include(p => p.Booking).FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw new NotFoundException("Payment", id);

    private async Task<Payment> LoadByBookingAsync(int bookingId, CancellationToken ct) =>
        await _db.Payments.Include(p => p.Proofs).Include(p => p.Booking).FirstOrDefaultAsync(p => p.BookingId == bookingId, ct) ?? throw new NotFoundException("Payment");

    private void EnsureParty(Booking b)
    {
        if (!BookingService.IsParty(b, _user)) throw new ForbiddenException();
    }

    private async Task SaveAsync(CancellationToken ct)
    {
        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new ConflictException(ErrorCodes.ConcurrencyConflict, "The payment was modified by another request. Please retry."); }
    }

    private static string? Trim(string? s, int max) => string.IsNullOrWhiteSpace(s) ? null : s.Trim().Length <= max ? s.Trim() : s.Trim()[..max];
}
