using Microsoft.EntityFrameworkCore;
using SmartFix.Application.Common.Interfaces;
using SmartFix.Application.Common.Models;
using SmartFix.Application.DTOs;
using SmartFix.Domain.Entities;
using SmartFix.Domain.Enums;
using SmartFix.Domain.Exceptions;
using SmartFix.Domain.Services;

namespace SmartFix.Application.Services;

public class AdminService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUser _user;
    private readonly IAuditLogger _audit;
    private readonly NotificationService _notifications;
    private readonly BookingService _bookings;
    private readonly IAccountStatusChecker _accountStatus;

    public AdminService(IAppDbContext db, ICurrentUser user, IAuditLogger audit, NotificationService notifications, BookingService bookings, IAccountStatusChecker accountStatus)
    {
        _db = db;
        _user = user;
        _audit = audit;
        _notifications = notifications;
        _bookings = bookings;
        _accountStatus = accountStatus;
    }

    public async Task<AdminDashboardDto> GetDashboardAsync(CancellationToken ct = default)
    {
        var pendingVerifications = await _db.Technicians.CountAsync(t => t.VerificationStatus == VerificationStatus.PendingVerification && t.DeletedAt == null, ct);
        var openBookings = await _db.Bookings.CountAsync(b => b.Status == BookingStatus.REQUESTED || BookingStateMachine.ActiveStatuses.Contains(b.Status) || b.Status == BookingStatus.COMPLETED, ct);
        var openComplaints = await _db.Complaints.CountAsync(c => c.Status != ComplaintStatus.RESOLVED, ct);
        var paymentsAwaiting = await _db.Payments.CountAsync(p => p.Status == PaymentStatus.AWAITING_VERIFICATION, ct);
        var customers = await _db.Customers.CountAsync(c => c.DeletedAt == null, ct);
        var technicians = await _db.Technicians.CountAsync(t => t.DeletedAt == null, ct);
        var verified = await _db.Technicians.CountAsync(t => t.DeletedAt == null && t.VerificationStatus == VerificationStatus.Verified, ct);
        var pendingPayouts = await _db.Payouts.CountAsync(p => p.Status == PayoutStatus.AVAILABLE, ct);
        var settlementsAwaiting = await _db.CommissionSettlements.CountAsync(s => s.Status == SettlementStatus.PENDING_VERIFICATION, ct);
        var outstandingCommission = await _db.CommissionDebts.Where(d => d.Status == CommissionDebtStatus.OUTSTANDING).Select(d => d.Amount - d.SettledAmount).ToListAsync(ct);
        var byStatus = await _db.Bookings.GroupBy(b => b.Status).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        var recentAudit = await _db.AuditLogs.AsNoTracking().OrderByDescending(a => a.CreatedAt).Take(8).ToListAsync(ct);
        return new AdminDashboardDto(pendingVerifications, openBookings, openComplaints, paymentsAwaiting, customers, technicians, verified, pendingPayouts,
            settlementsAwaiting, CommissionLedger.Round(outstandingCommission.Sum()),
            byStatus.ToDictionary(x => x.Key.ToString(), x => x.Count), recentAudit.Select(a => a.ToDto()).ToList());
    }

    // ---------------------------------------------------------------- technicians

    public async Task<PagedResult<AdminTechnicianListItemDto>> ListTechniciansAsync(VerificationStatus? verification, AccountStatus? status, bool includeDeleted, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var q = _db.Technicians.AsNoTracking().AsQueryable();
        if (!includeDeleted) q = q.Where(t => t.DeletedAt == null);
        if (verification is not null) q = q.Where(t => t.VerificationStatus == verification);
        if (status is not null) q = q.Where(t => t.Status == status);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            q = q.Where(t => t.FullName.Contains(s) || t.Nickname.Contains(s) || t.Email.Contains(s) || (t.Phone != null && t.Phone.Contains(s)) || t.Id.ToString() == s);
        }
        return await q.OrderBy(t => t.VerificationStatus == VerificationStatus.PendingVerification ? 0 : 1).ThenByDescending(t => t.CreatedAt)
            .Select(t => new AdminTechnicianListItemDto(t.Id, t.FullName, t.Nickname, t.Email, t.Phone, t.VerificationStatus, t.Status, t.DeletedAt, t.AverageRating, t.RatingCount,
                _db.Bookings.Count(b => b.TechnicianId == t.Id && BookingStateMachine.ActiveStatuses.Contains(b.Status)), t.VerificationDocs.Count, t.CreatedAt))
            .ToPagedResultAsync(page, pageSize, ct);
    }

    public async Task<AdminTechnicianDetailDto> GetTechnicianAsync(int id, CancellationToken ct = default)
    {
        var t = await _db.Technicians.AsNoTracking()
            .Include(x => x.Skills).ThenInclude(s => s.ServiceCategory).Include(x => x.Areas).ThenInclude(a => a.Area)
            .Include(x => x.AvailabilitySlots).Include(x => x.VerificationDocs)
            .FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Technician", id);
        var active = await _bookings.CountActiveAsync(id, ct);
        var completed = await _db.Bookings.CountAsync(b => b.TechnicianId == id && (b.Status == BookingStatus.COMPLETED || b.Status == BookingStatus.CLOSED), ct);
        var recent = await _bookings.ListAsync(null, id, null, null, false, 1, 10, ct);
        return new AdminTechnicianDetailDto(TechnicianService.ToProfile(t), t.BlockReason, t.BlockedAt, t.DeletedAt, t.DeleteReason, t.VerifiedAt, t.PenaltyPoints, active, completed, recent.Items);
    }

    public async Task<AdminTechnicianDetailDto> ApproveTechnicianAsync(int id, string? note, CancellationToken ct = default)
    {
        var t = await LoadTechnician(id, ct);
        if (t.VerificationStatus == VerificationStatus.Verified) throw new BusinessRuleException(ErrorCodes.InvalidStateTransition, "Technician is already verified.");
        t.VerificationStatus = VerificationStatus.Verified;
        t.VerificationNote = Trim(note, 1000);
        t.VerifiedAt = DateTime.UtcNow;
        t.VerifiedByAdminId = _user.Id;
        t.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("technician.verification.approved", "Technician", t.Id, new { note = t.VerificationNote }, ct);
        await _notifications.NotifyAsync(UserRole.Technician, t.Id, NotificationType.VerificationApproved, "Technician", t.Id, new { note = t.VerificationNote }, ct);
        return await GetTechnicianAsync(id, ct);
    }

    public async Task<AdminTechnicianDetailDto> RejectTechnicianAsync(int id, string? note, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(note)) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "A rejection note is required.");
        var t = await LoadTechnician(id, ct);
        t.VerificationStatus = VerificationStatus.Rejected;
        t.VerificationNote = Trim(note, 1000);
        t.VerifiedAt = null;
        t.VerifiedByAdminId = null;
        t.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("technician.verification.rejected", "Technician", t.Id, new { note = t.VerificationNote }, ct);
        await _notifications.NotifyAsync(UserRole.Technician, t.Id, NotificationType.VerificationRejected, "Technician", t.Id, new { note = t.VerificationNote }, ct);
        return await GetTechnicianAsync(id, ct);
    }

    public async Task<AdminTechnicianDetailDto> BlockTechnicianAsync(int id, string reason, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(reason)) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "A reason is required.");
        var t = await LoadTechnician(id, ct);
        t.Status = AccountStatus.Blocked;
        t.BlockReason = Trim(reason, 1000);
        t.BlockedAt = DateTime.UtcNow;
        t.UpdatedAt = DateTime.UtcNow;
        await RevokeTokensAsync(UserRole.Technician, id, ct);
        await _db.SaveChangesAsync(ct);
        _accountStatus.Invalidate(UserRole.Technician, id);
        await _audit.LogAsync("technician.blocked", "Technician", t.Id, new { reason = t.BlockReason }, ct);
        return await GetTechnicianAsync(id, ct);
    }

    public async Task<AdminTechnicianDetailDto> UnblockTechnicianAsync(int id, CancellationToken ct = default)
    {
        var t = await LoadTechnician(id, ct);
        t.Status = AccountStatus.Active;
        t.BlockReason = null;
        t.BlockedAt = null;
        t.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        _accountStatus.Invalidate(UserRole.Technician, id);
        await _audit.LogAsync("technician.unblocked", "Technician", t.Id, null, ct);
        return await GetTechnicianAsync(id, ct);
    }

    /// <summary>Soft delete: the row stays for bookings/payouts history, the account can no longer sign in.</summary>
    public async Task SoftDeleteTechnicianAsync(int id, string reason, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(reason)) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "A reason is required.");
        var t = await LoadTechnician(id, ct);
        if (await _bookings.CountActiveAsync(id, ct) > 0) throw new BusinessRuleException(ErrorCodes.InvalidStateTransition, "Technician has active bookings.");
        t.DeletedAt = DateTime.UtcNow;
        t.DeleteReason = Trim(reason, 1000);
        t.IsAvailable = false;
        t.UpdatedAt = DateTime.UtcNow;
        await RevokeTokensAsync(UserRole.Technician, id, ct);
        var registry = await _db.EmailRegistry.FirstOrDefaultAsync(e => e.Role == UserRole.Technician && e.AccountId == id, ct);
        if (registry is not null) _db.EmailRegistry.Remove(registry); // frees the email for a future registration
        await _db.SaveChangesAsync(ct);
        _accountStatus.Invalidate(UserRole.Technician, id);
        await _audit.LogAsync("technician.deleted", "Technician", t.Id, new { reason = t.DeleteReason }, ct);
    }

    // ---------------------------------------------------------------- customers

    public async Task<PagedResult<AdminCustomerDto>> ListCustomersAsync(AccountStatus? status, bool includeDeleted, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var q = _db.Customers.AsNoTracking().AsQueryable();
        if (!includeDeleted) q = q.Where(c => c.DeletedAt == null);
        if (status is not null) q = q.Where(c => c.Status == status);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            q = q.Where(c => c.FullName.Contains(s) || c.Email.Contains(s) || (c.Phone != null && c.Phone.Contains(s)) || c.Id.ToString() == s);
        }
        return await q.OrderByDescending(c => c.CreatedAt)
            .Select(c => new AdminCustomerDto(c.Id, c.FullName, c.Email, c.Phone, c.Status, c.BlockReason, c.DeletedAt, _db.Bookings.Count(b => b.CustomerId == c.Id), c.CreatedAt))
            .ToPagedResultAsync(page, pageSize, ct);
    }

    public async Task SetCustomerBlockedAsync(int id, bool blocked, string? reason, CancellationToken ct = default)
    {
        var c = await _db.Customers.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Customer", id);
        if (blocked && string.IsNullOrWhiteSpace(reason)) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "A reason is required.");
        c.Status = blocked ? AccountStatus.Blocked : AccountStatus.Active;
        c.BlockReason = blocked ? Trim(reason, 1000) : null;
        c.BlockedAt = blocked ? DateTime.UtcNow : null;
        c.UpdatedAt = DateTime.UtcNow;
        if (blocked) await RevokeTokensAsync(UserRole.Customer, id, ct);
        await _db.SaveChangesAsync(ct);
        _accountStatus.Invalidate(UserRole.Customer, id);
        await _audit.LogAsync(blocked ? "customer.blocked" : "customer.unblocked", "Customer", c.Id, blocked ? new { reason = c.BlockReason } : null, ct);
    }

    public async Task SoftDeleteCustomerAsync(int id, string reason, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(reason)) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "A reason is required.");
        var c = await _db.Customers.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Customer", id);
        c.DeletedAt = DateTime.UtcNow;
        c.DeleteReason = Trim(reason, 1000);
        c.UpdatedAt = DateTime.UtcNow;
        await RevokeTokensAsync(UserRole.Customer, id, ct);
        var registry = await _db.EmailRegistry.FirstOrDefaultAsync(e => e.Role == UserRole.Customer && e.AccountId == id, ct);
        if (registry is not null) _db.EmailRegistry.Remove(registry);
        await _db.SaveChangesAsync(ct);
        _accountStatus.Invalidate(UserRole.Customer, id);
        await _audit.LogAsync("customer.deleted", "Customer", c.Id, new { reason = c.DeleteReason }, ct);
    }

    private async Task<Technician> LoadTechnician(int id, CancellationToken ct) =>
        await _db.Technicians.FirstOrDefaultAsync(t => t.Id == id && t.DeletedAt == null, ct) ?? throw new NotFoundException("Technician", id);

    private async Task RevokeTokensAsync(UserRole role, int accountId, CancellationToken ct)
    {
        var tokens = await _db.RefreshTokens.Where(t => t.Role == role && t.AccountId == accountId && t.RevokedAt == null).ToListAsync(ct);
        foreach (var t in tokens) { t.RevokedAt = DateTime.UtcNow; t.RevokeReason = "admin-action"; }
    }

    private static string? Trim(string? s, int max) => string.IsNullOrWhiteSpace(s) ? null : s.Trim().Length <= max ? s.Trim() : s.Trim()[..max];
}
