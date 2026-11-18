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
/// Technician → platform commission settlement for cash bookings.
/// The technician declares a transfer (reference + optional receipt); nothing changes until an administrator verifies
/// it. Verified amounts are allocated to the oldest outstanding debts; a technician with any outstanding debt cannot
/// take new jobs.
/// </summary>
public class CommissionSettlementService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUser _user;
    private readonly IPlatformSettingsProvider _settings;
    private readonly IUploadProcessor _uploads;
    private readonly IAuditLogger _audit;
    private readonly NotificationService _notifications;

    public CommissionSettlementService(IAppDbContext db, ICurrentUser user, IPlatformSettingsProvider settings, IUploadProcessor uploads,
        IAuditLogger audit, NotificationService notifications)
    {
        _db = db;
        _user = user;
        _settings = settings;
        _uploads = uploads;
        _audit = audit;
        _notifications = notifications;
    }

    // ---------------------------------------------------------------- eligibility

    /// <summary>Outstanding commission for a technician (0 when nothing is owed).</summary>
    public async Task<decimal> OutstandingAsync(int technicianId, CancellationToken ct = default)
    {
        var debts = await _db.CommissionDebts.AsNoTracking().Where(d => d.TechnicianId == technicianId && d.Status == CommissionDebtStatus.OUTSTANDING).ToListAsync(ct);
        return CommissionLedger.Outstanding(debts);
    }

    public static IQueryable<Technician> WithoutOutstandingDebt(IQueryable<Technician> technicians, IQueryable<CommissionDebt> debts) =>
        technicians.Where(t => !debts.Any(d => d.TechnicianId == t.Id && d.Status == CommissionDebtStatus.OUTSTANDING));

    /// <summary>Throws COMMISSION_DEBT_OUTSTANDING when the technician owes commission and therefore cannot take new jobs.</summary>
    public async Task EnsureEligibleForNewJobsAsync(int technicianId, CancellationToken ct = default)
    {
        var outstanding = await OutstandingAsync(technicianId, ct);
        if (outstanding > 0m)
            throw new BusinessRuleException(ErrorCodes.CommissionDebtOutstanding,
                $"Outstanding platform commission of {outstanding:0.00} EGP must be settled and verified before accepting new jobs.", new { outstanding });
    }

    // ---------------------------------------------------------------- technician

    public async Task<CommissionAccountDto> GetMyAccountAsync(CancellationToken ct = default)
    {
        if (_user.Role != UserRole.Technician) throw new ForbiddenException();
        return await BuildAccountAsync(_user.Id, ct);
    }

    public async Task<CommissionAccountDto> BuildAccountAsync(int technicianId, CancellationToken ct)
    {
        var debts = await _db.CommissionDebts.AsNoTracking().Include(d => d.Booking).Where(d => d.TechnicianId == technicianId)
            .OrderByDescending(d => d.CreatedAt).ToListAsync(ct);
        var settlements = await _db.CommissionSettlements.AsNoTracking().Include(s => s.Technician).Include(s => s.Allocations).ThenInclude(a => a.Debt)
            .Where(s => s.TechnicianId == technicianId).OrderByDescending(s => s.SubmittedAt).ToListAsync(ct);
        var settings = await _settings.GetAsync(ct);
        var outstanding = CommissionLedger.Outstanding(debts);
        var pending = CommissionLedger.Round(settlements.Where(s => s.Status == SettlementStatus.PENDING_VERIFICATION).Sum(s => s.DeclaredAmount));
        return new CommissionAccountDto(
            CommissionLedger.Round(debts.Sum(d => d.Amount)),
            CommissionLedger.Round(debts.Sum(d => d.SettledAmount)),
            outstanding,
            pending,
            outstanding > 0m,
            debts.FirstOrDefault()?.Currency ?? "EGP",
            debts.Select(d => d.ToDto()).ToList(),
            settlements.Select(s => s.ToDto()).ToList(),
            new[] { PaymentService.BuildInstructions(PaymentMethod.BANK_TRANSFER, settings), PaymentService.BuildInstructions(PaymentMethod.INSTAPAY, settings) });
    }

    /// <summary>Technician declares a transfer to the platform. Status stays PENDING_VERIFICATION until an admin verifies it.</summary>
    public async Task<CommissionSettlementDto> SubmitAsync(SubmitSettlementRequest request, UploadedFile? receipt, CancellationToken ct = default)
    {
        if (_user.Role != UserRole.Technician) throw new ForbiddenException();
        var errors = new Dictionary<string, string[]>();
        var amount = CommissionLedger.Round(request.Amount);
        if (amount <= 0m) errors["amount"] = new[] { "INVALID_AMOUNT" };
        if (!PaymentStateMachine.IsElectronic(request.Method)) errors["method"] = new[] { "INVALID_METHOD" };
        var reference = (request.TransferReference ?? string.Empty).Trim();
        if (reference.Length is < 4 or > 100) errors["transferReference"] = new[] { reference.Length == 0 ? "REQUIRED" : "INVALID_LENGTH" };
        if (errors.Count > 0) throw new ValidationFailedException(errors);

        var settings = await _settings.GetAsync(ct);
        if (request.Method == PaymentMethod.BANK_TRANSFER && !settings.BankConfigured || request.Method == PaymentMethod.INSTAPAY && !settings.InstaPayConfigured)
            throw new BusinessRuleException(ErrorCodes.PaymentMethodNotConfigured, "The platform has not configured this payment method yet.");

        var outstanding = await OutstandingAsync(_user.Id, ct);
        if (outstanding <= 0m) throw new BusinessRuleException(ErrorCodes.NoOutstandingDebt, "You have no outstanding commission to settle.");
        var pending = CommissionLedger.Round(await _db.CommissionSettlements.Where(s => s.TechnicianId == _user.Id && s.Status == SettlementStatus.PENDING_VERIFICATION).SumAsync(s => s.DeclaredAmount, ct));
        if (amount > CommissionLedger.Round(outstanding - pending))
            throw new BusinessRuleException(ErrorCodes.SettlementExceedsDebt,
                $"The declared amount exceeds your outstanding commission ({outstanding:0.00} EGP, of which {pending:0.00} EGP is already pending verification).", new { outstanding, pending });
        if (await _db.CommissionSettlements.AnyAsync(s => s.TechnicianId == _user.Id && s.TransferReference == reference, ct))
            throw new ConflictException(ErrorCodes.Conflict, "A settlement with this transfer reference was already submitted.");

        ProcessedUpload? stored = null;
        if (receipt is not null) stored = await _uploads.ProcessDocumentAsync(receipt.Content, receipt.FileName, receipt.Length, "settlement-receipts", ct);

        var now = DateTime.UtcNow;
        var settlement = new CommissionSettlement
        {
            TechnicianId = _user.Id, DeclaredAmount = amount, Currency = "EGP", Method = request.Method, TransferReference = reference,
            Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim()[..Math.Min(request.Note.Trim().Length, 500)],
            ReceiptStoragePath = stored?.StoragePath, ReceiptContentType = stored?.ContentType, ReceiptSizeBytes = stored?.SizeBytes, ReceiptFileName = stored?.SafeFileName,
            Status = SettlementStatus.PENDING_VERIFICATION, SubmittedAt = now, CreatedAt = now, UpdatedAt = now
        };
        _db.CommissionSettlements.Add(settlement);
        await _db.SaveChangesAsync(ct);
        await _notifications.NotifyAdminsAsync(NotificationType.SettlementSubmitted, "CommissionSettlement", settlement.Id, new { settlementId = settlement.Id, technicianId = _user.Id, amount, method = request.Method.ToString() }, ct);
        settlement.Technician = await _db.Technicians.AsNoTracking().FirstAsync(t => t.Id == _user.Id, ct);
        return settlement.ToDto();
    }

    // ---------------------------------------------------------------- admin

    public async Task<PagedResult<CommissionSettlementDto>> AdminListAsync(SettlementStatus? status, int? technicianId, int page, int pageSize, CancellationToken ct = default)
    {
        if (_user.Role != UserRole.Admin) throw new ForbiddenException();
        var q = _db.CommissionSettlements.AsNoTracking().Include(s => s.Technician).Include(s => s.Allocations).ThenInclude(a => a.Debt).AsQueryable();
        if (status is not null) q = q.Where(s => s.Status == status);
        if (technicianId is not null) q = q.Where(s => s.TechnicianId == technicianId);
        var paged = await q.OrderBy(s => s.Status == SettlementStatus.PENDING_VERIFICATION ? 0 : 1).ThenByDescending(s => s.SubmittedAt).ToPagedResultAsync(page, pageSize, ct);
        return new PagedResult<CommissionSettlementDto>(paged.Items.Select(s => s.ToDto()).ToList(), paged.Page, paged.PageSize, paged.TotalCount);
    }

    public async Task<CommissionAccountDto> AdminAccountAsync(int technicianId, CancellationToken ct = default)
    {
        if (_user.Role != UserRole.Admin) throw new ForbiddenException();
        if (!await _db.Technicians.AnyAsync(t => t.Id == technicianId, ct)) throw new NotFoundException("Technician", technicianId);
        return await BuildAccountAsync(technicianId, ct);
    }

    public async Task<IReadOnlyList<AdminTechnicianCommissionDto>> AdminDebtorsAsync(CancellationToken ct = default)
    {
        if (_user.Role != UserRole.Admin) throw new ForbiddenException();
        var debts = await _db.CommissionDebts.AsNoTracking().Include(d => d.Technician).Where(d => d.Status == CommissionDebtStatus.OUTSTANDING).ToListAsync(ct);
        var pending = await _db.CommissionSettlements.AsNoTracking().Where(s => s.Status == SettlementStatus.PENDING_VERIFICATION)
            .GroupBy(s => s.TechnicianId).Select(g => new { TechnicianId = g.Key, Amount = g.Sum(s => s.DeclaredAmount) }).ToListAsync(ct);
        return debts.GroupBy(d => d.TechnicianId)
            .Select(g => new AdminTechnicianCommissionDto(g.Key, g.First().Technician.FullName, CommissionLedger.Outstanding(g.ToList()),
                CommissionLedger.Round(pending.FirstOrDefault(p => p.TechnicianId == g.Key)?.Amount ?? 0m), g.Count(), g.First().Currency))
            .OrderByDescending(x => x.OutstandingAmount).ToList();
    }

    /// <summary>
    /// Administrator confirms the transfer arrived. The verified amount (defaults to the declared amount) is allocated
    /// to the oldest outstanding debts; only then does the technician's eligibility change.
    /// </summary>
    public async Task<CommissionSettlementDto> VerifyAsync(int settlementId, VerifySettlementRequest request, CancellationToken ct = default)
    {
        if (_user.Role != UserRole.Admin) throw new ForbiddenException();
        var result = await _db.ExecuteInTransactionAsync(async token =>
        {
            var s = await _db.CommissionSettlements.Include(x => x.Technician).Include(x => x.Allocations).ThenInclude(a => a.Debt).FirstOrDefaultAsync(x => x.Id == settlementId, token)
                    ?? throw new NotFoundException("CommissionSettlement", settlementId);
            if (s.Status == SettlementStatus.VERIFIED) return s; // idempotent retry
            if (s.Status != SettlementStatus.PENDING_VERIFICATION)
                throw new BusinessRuleException(ErrorCodes.InvalidPaymentState, $"Settlement in status {s.Status} cannot be verified.");

            var verified = CommissionLedger.Round(request.VerifiedAmount ?? s.DeclaredAmount);
            if (verified <= 0m || verified > s.DeclaredAmount)
                throw new ValidationFailedException(new Dictionary<string, string[]> { ["verifiedAmount"] = new[] { "INVALID_AMOUNT" } });

            var debts = await _db.CommissionDebts.Where(d => d.TechnicianId == s.TechnicianId && d.Status == CommissionDebtStatus.OUTSTANDING).OrderBy(d => d.CreatedAt).ThenBy(d => d.Id).ToListAsync(token);
            var now = DateTime.UtcNow;
            var lines = CommissionLedger.Allocate(s, verified, debts, now);
            foreach (var line in lines) _db.CommissionSettlementAllocations.Add(line);

            s.Status = SettlementStatus.VERIFIED;
            s.VerifiedAmount = verified;
            s.ReviewedAt = now;
            s.ReviewedByAdminId = _user.Id;
            s.RejectionReason = null;
            if (!string.IsNullOrWhiteSpace(request.Note)) s.Note = string.IsNullOrWhiteSpace(s.Note) ? request.Note.Trim() : $"{s.Note}\n[admin] {request.Note.Trim()}";
            s.UpdatedAt = now;
            await _db.SaveChangesAsync(token);
            await _audit.LogAsync("settlement.verified", "CommissionSettlement", s.Id,
                new { technicianId = s.TechnicianId, declared = s.DeclaredAmount, verified, reference = s.TransferReference, allocations = lines.Select(l => new { l.DebtId, l.Amount }) }, token);
            await _db.SaveChangesAsync(token);
            return s;
        }, ct);

        await _notifications.NotifyAsync(UserRole.Technician, result.TechnicianId, NotificationType.SettlementVerified, "CommissionSettlement", result.Id,
            new { settlementId = result.Id, amount = result.VerifiedAmount, currency = result.Currency }, ct);
        return result.ToDto();
    }

    public async Task<CommissionSettlementDto> RejectAsync(int settlementId, string reason, CancellationToken ct = default)
    {
        if (_user.Role != UserRole.Admin) throw new ForbiddenException();
        if (string.IsNullOrWhiteSpace(reason)) throw new ValidationFailedException(new Dictionary<string, string[]> { ["reason"] = new[] { "REQUIRED" } });
        var s = await _db.CommissionSettlements.Include(x => x.Technician).Include(x => x.Allocations).FirstOrDefaultAsync(x => x.Id == settlementId, ct)
                ?? throw new NotFoundException("CommissionSettlement", settlementId);
        if (s.Status != SettlementStatus.PENDING_VERIFICATION)
            throw new BusinessRuleException(ErrorCodes.InvalidPaymentState, $"Settlement in status {s.Status} cannot be rejected.");
        var now = DateTime.UtcNow;
        s.Status = SettlementStatus.REJECTED;
        s.ReviewedAt = now;
        s.ReviewedByAdminId = _user.Id;
        s.RejectionReason = reason.Trim()[..Math.Min(reason.Trim().Length, 500)];
        s.UpdatedAt = now;
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("settlement.rejected", "CommissionSettlement", s.Id, new { technicianId = s.TechnicianId, declared = s.DeclaredAmount, reference = s.TransferReference, reason = s.RejectionReason }, ct);
        await _notifications.NotifyAsync(UserRole.Technician, s.TechnicianId, NotificationType.SettlementRejected, "CommissionSettlement", s.Id,
            new { settlementId = s.Id, reason = s.RejectionReason }, ct);
        return s.ToDto();
    }
}
