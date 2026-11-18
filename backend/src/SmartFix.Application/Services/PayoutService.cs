using Microsoft.EntityFrameworkCore;
using SmartFix.Application.Common.Interfaces;
using SmartFix.Application.Common.Payouts;
using SmartFix.Application.Common.Models;
using SmartFix.Application.Common.Persistence;
using SmartFix.Application.DTOs;
using SmartFix.Domain.Entities;
using SmartFix.Domain.Enums;
using SmartFix.Domain.Exceptions;
using SmartFix.Domain.Services;

namespace SmartFix.Application.Services;

/// <summary>
/// Platform → technician payouts for electronically paid bookings (bank transfer / InstaPay).
/// A payout row is created when the customer's transfer is verified (PENDING = held), becomes AVAILABLE once the
/// service is completed, and PAID when an administrator records the manual transfer. Cash bookings never create payouts.
/// </summary>
public class PayoutService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUser _user;
    private readonly IAuditLogger _audit;
    private readonly NotificationService _notifications;
    private readonly ISensitiveDataProtector _protector;

    public PayoutService(IAppDbContext db, ICurrentUser user, IAuditLogger audit, NotificationService notifications, ISensitiveDataProtector protector)
    {
        _db = db;
        _user = user;
        _audit = audit;
        _notifications = notifications;
        _protector = protector;
    }

    /// <summary>Payout with everything the DTO needs, including the technician's payout account and the destination snapshot.</summary>
    private IQueryable<Payout> WithDestination() => _db.Payouts
        .Include(p => p.Booking).Include(p => p.Payment)
        .Include(p => p.Technician).ThenInclude(t => t.PayoutDetails)
        .Include(p => p.DestinationSnapshot);

    /// <summary>
    /// Idempotent reconciliation called after a payment verification or a booking completion. Does not call
    /// SaveChanges — the caller owns the transaction.
    /// </summary>
    public async Task SyncPayoutAsync(Booking booking, Payment payment, CancellationToken ct)
    {
        if (!PaymentStateMachine.IsElectronic(payment.Method) || payment.Status != PaymentStatus.PAID) return;
        var payout = await _db.Payouts.FirstOrDefaultAsync(x => x.BookingId == booking.Id, ct);
        var now = DateTime.UtcNow;
        if (payout is null)
        {
            payout = new Payout
            {
                BookingId = booking.Id, TechnicianId = booking.TechnicianId, PaymentId = payment.Id, TotalAmount = booking.TotalAmount,
                CommissionAmount = booking.CommissionAmount, PayoutAmount = booking.TechnicianPayout, Currency = booking.Currency,
                Status = PayoutStatus.PENDING, CreatedAt = now, UpdatedAt = now
            };
            _db.Payouts.Add(payout);
        }
        if (payout.Status == PayoutStatus.PENDING && booking.Status is BookingStatus.COMPLETED or BookingStatus.CLOSED)
        {
            payout.Status = PayoutStatus.AVAILABLE;
            payout.AvailableAt = now;
            payout.UpdatedAt = now;
        }
    }

    public async Task<TechnicianPayoutsDto> GetMineAsync(CancellationToken ct = default)
    {
        var items = await WithDestination().AsNoTracking()
            .Where(p => p.TechnicianId == _user.Id).OrderByDescending(p => p.CreatedAt).ToListAsync(ct);
        return new TechnicianPayoutsDto(Summarize(items), items.Select(p => p.ToDto()).ToList());
    }

    public async Task<PayoutSummaryDto> SummaryForTechnicianAsync(int technicianId, CancellationToken ct = default)
    {
        var items = await _db.Payouts.AsNoTracking().Where(p => p.TechnicianId == technicianId).ToListAsync(ct);
        return Summarize(items);
    }

    public static PayoutSummaryDto Summarize(IReadOnlyCollection<Payout> items) => new(
        items.Sum(p => p.TotalAmount), items.Sum(p => p.CommissionAmount), items.Sum(p => p.PayoutAmount),
        items.Where(p => p.Status == PayoutStatus.PENDING).Sum(p => p.PayoutAmount),
        items.Where(p => p.Status == PayoutStatus.AVAILABLE).Sum(p => p.PayoutAmount),
        items.Where(p => p.Status == PayoutStatus.PAID).Sum(p => p.PayoutAmount),
        items.Count, items.FirstOrDefault()?.Currency ?? "EGP");

    public async Task<PagedResult<PayoutDto>> AdminListAsync(PayoutStatus? status, int? technicianId, int page, int pageSize, CancellationToken ct = default)
    {
        var q = WithDestination().AsNoTracking();
        if (status is not null) q = q.Where(p => p.Status == status);
        if (technicianId is not null) q = q.Where(p => p.TechnicianId == technicianId);
        var paged = await q.OrderBy(p => p.Status == PayoutStatus.AVAILABLE ? 0 : p.Status == PayoutStatus.PENDING ? 1 : 2).ThenByDescending(p => p.CreatedAt).ToPagedResultAsync(page, pageSize, ct);
        return new PagedResult<PayoutDto>(paged.Items.Select(p => p.ToDto()).ToList(), paged.Page, paged.PageSize, paged.TotalCount);
    }

    /// <summary>
    /// Administrator view used while preparing a transfer: the payout, the technician's configured account(s) with
    /// full values (the administrator needs them to execute the transfer in the bank / InstaPay app) and, once paid,
    /// the immutable snapshot of the destination that was actually used.
    /// </summary>
    public async Task<AdminPayoutDetailDto> AdminGetAsync(int id, CancellationToken ct = default)
    {
        if (_user.Role != UserRole.Admin) throw new ForbiddenException();
        var payout = await WithDestination().AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Payout", id);
        var details = PayoutDestinationMapper.ToDto(payout.Technician.PayoutDetails, _protector, includeFullValues: true);
        var snapshot = payout.DestinationSnapshot is null ? null : PayoutDestinationMapper.ToDto(payout.DestinationSnapshot, _protector);
        if (details.Configured || snapshot is not null)
        {
            await _audit.LogAsync("payout_details.viewed", "Payout", payout.Id, new { payout.TechnicianId, preferredMethod = details.PreferredMethod?.ToString(), snapshot = snapshot is not null }, ct);
            await _db.SaveChangesAsync(ct);
        }
        return new AdminPayoutDetailDto(payout.ToDto(), details, snapshot);
    }

    /// <summary>
    /// Administrator records the manual transfer to the technician. Only AVAILABLE payouts can be paid. The
    /// destination that was actually used is frozen in a <see cref="PayoutDestinationSnapshot"/> inside the same
    /// transaction: by default the technician's configured account for the chosen method; when the technician has
    /// none for that method the administrator must supply the destination explicitly (recorded as ADMIN_ENTERED).
    /// </summary>
    public async Task<PayoutDto> MarkPaidAsync(int id, MarkPayoutPaidRequest request, CancellationToken ct = default)
    {
        if (_user.Role != UserRole.Admin) throw new ForbiddenException();
        if (!PaymentStateMachine.IsElectronic(request.Method)) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "Payouts are transferred by bank transfer or InstaPay.");
        if (string.IsNullOrWhiteSpace(request.BankTransferReference)) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "A transfer reference is required.");

        var p = await _db.ExecuteInTransactionAsync(async token =>
        {
            var payout = await WithDestination().FirstOrDefaultAsync(x => x.Id == id, token) ?? throw new NotFoundException("Payout", id);
            if (payout.Status == PayoutStatus.PAID)
            {
                if (string.Equals(payout.BankTransferReference, request.BankTransferReference.Trim(), StringComparison.Ordinal)) return payout; // idempotent retry
                throw new BusinessRuleException(ErrorCodes.InvalidPaymentState, "This payout has already been paid.");
            }
            if (payout.Status != PayoutStatus.AVAILABLE)
                throw new BusinessRuleException(ErrorCodes.BookingNotCompleted, "Earnings are released only after the service is completed.");
            if (payout.Payment.Status != PaymentStatus.PAID)
                throw new BusinessRuleException(ErrorCodes.PaymentNotVerified, "The customer's payment is not verified.");

            var now = DateTime.UtcNow;
            var snapshot = BuildSnapshot(payout, request, now);
            payout.Status = PayoutStatus.PAID;
            payout.PaidAt = now;
            payout.PaidByAdminId = _user.Id;
            payout.Method = request.Method;
            payout.BankTransferReference = request.BankTransferReference.Trim();
            payout.Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
            payout.UpdatedAt = now;
            payout.DestinationSnapshot = snapshot;
            _db.PayoutDestinationSnapshots.Add(snapshot);
            await _db.SaveChangesAsync(token);
            // Masked destination only — full account identifiers never reach the audit log.
            await _audit.LogAsync("payout.paid", "Payout", payout.Id, new
            {
                payout.BookingId, payout.TechnicianId, payout.PayoutAmount, payout.Currency, method = request.Method.ToString(), reference = payout.BankTransferReference,
                destination = snapshot.AccountIdentifierMasked, destinationSource = snapshot.Source.ToString()
            }, token);
            await _db.SaveChangesAsync(token);
            return payout;
        }, ct);

        await _notifications.NotifyAsync(UserRole.Technician, p.TechnicianId, NotificationType.PayoutPaid, "Payout", p.Id, new { payoutId = p.Id, bookingId = p.BookingId, amount = p.PayoutAmount, currency = p.Currency }, ct);
        return p.ToDto();
    }

    /// <summary>
    /// Freezes the destination for a payout being marked paid. Pure with respect to the database so it can be unit
    /// tested: the technician's configured account for <c>request.Method</c> wins unless the administrator entered one.
    /// </summary>
    public PayoutDestinationSnapshot BuildSnapshot(Payout payout, MarkPayoutPaidRequest request, DateTime now)
    {
        var reference = request.BankTransferReference.Trim();
        var d = request.Destination;
        if (d is not null)
        {
            if (!PayoutDestinationRules.IsValidHolderName(d.HolderName)) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "The account holder name is required.");
            if (request.Method == PaymentMethod.BANK_TRANSFER)
            {
                if (!PayoutDestinationRules.IsValidBankName(d.BankName) || !PayoutDestinationRules.IsValidAccountNumber(d.AccountNumber))
                    throw new BusinessRuleException(ErrorCodes.ValidationFailed, "Bank name and a valid account number are required.");
                if (!string.IsNullOrWhiteSpace(d.Iban) && !PayoutDestinationRules.IsValidIban(d.Iban)) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "Invalid IBAN.");
                var account = PayoutDestinationRules.NormalizeAccountNumber(d.AccountNumber!);
                var iban = string.IsNullOrWhiteSpace(d.Iban) ? null : PayoutDestinationRules.NormalizeIban(d.Iban);
                return NewSnapshot(payout, PaymentMethod.BANK_TRANSFER, PayoutDestinationSource.ADMIN_ENTERED, d.HolderName.Trim(), d.BankName!.Trim(),
                    _protector.Protect(account), PayoutDestinationRules.MaskLast4(account), iban is null ? null : _protector.Protect(iban), iban is null ? null : PayoutDestinationRules.MaskIban(iban), null, null, reference, now);
            }
            if (!PayoutDestinationRules.IsValidInstaPayIdentifier(d.InstaPayIdentifier)) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "A valid InstaPay identifier is required.");
            if (!string.IsNullOrWhiteSpace(d.Mobile) && !PayoutDestinationRules.IsValidMobile(d.Mobile)) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "Invalid mobile number.");
            var identifier = PayoutDestinationRules.NormalizeInstaPayIdentifier(d.InstaPayIdentifier!);
            var mobile = string.IsNullOrWhiteSpace(d.Mobile) ? null : PayoutDestinationRules.NormalizeMobile(d.Mobile);
            return NewSnapshot(payout, PaymentMethod.INSTAPAY, PayoutDestinationSource.ADMIN_ENTERED, d.HolderName.Trim(), null,
                _protector.Protect(identifier), PayoutDestinationRules.MaskInstaPayIdentifier(identifier), null, null, mobile is null ? null : _protector.Protect(mobile), mobile is null ? null : PayoutDestinationRules.MaskMobile(mobile), reference, now);
        }

        var configured = payout.Technician?.PayoutDetails;
        if (request.Method == PaymentMethod.BANK_TRANSFER)
        {
            if (configured is null || !configured.BankConfigured)
                throw new BusinessRuleException(ErrorCodes.PayoutDestinationMissing, "The technician has no bank account configured for payouts. Ask the technician to add it or enter the destination that was used.");
            return NewSnapshot(payout, PaymentMethod.BANK_TRANSFER, PayoutDestinationSource.TECHNICIAN_PROFILE, configured.BankBeneficiaryName!, configured.BankName,
                configured.BankAccountNumberEncrypted!, configured.BankAccountNumberMasked!, configured.BankIbanEncrypted, configured.BankIbanMasked, null, null, reference, now);
        }
        if (configured is null || !configured.InstaPayConfigured)
            throw new BusinessRuleException(ErrorCodes.PayoutDestinationMissing, "The technician has no InstaPay account configured for payouts. Ask the technician to add it or enter the destination that was used.");
        return NewSnapshot(payout, PaymentMethod.INSTAPAY, PayoutDestinationSource.TECHNICIAN_PROFILE, configured.InstaPayHolderName!, null,
            configured.InstaPayIdentifierEncrypted!, configured.InstaPayIdentifierMasked!, null, null, configured.InstaPayMobileEncrypted, configured.InstaPayMobileMasked, reference, now);
    }

    private PayoutDestinationSnapshot NewSnapshot(Payout payout, PaymentMethod method, PayoutDestinationSource source, string holder, string? bankName,
        string identifierEncrypted, string identifierMasked, string? ibanEncrypted, string? ibanMasked, string? mobileEncrypted, string? mobileMasked, string reference, DateTime now) =>
        new()
        {
            PayoutId = payout.Id, TechnicianId = payout.TechnicianId, Method = method, Source = source, HolderName = holder, BankName = bankName,
            AccountIdentifierEncrypted = identifierEncrypted, AccountIdentifierMasked = identifierMasked, IbanEncrypted = ibanEncrypted, IbanMasked = ibanMasked,
            MobileEncrypted = mobileEncrypted, MobileMasked = mobileMasked, TransferReference = reference, RecordedAt = now, RecordedByAdminId = _user.Id, CreatedAt = now
        };
}
