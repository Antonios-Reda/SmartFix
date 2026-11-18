using Microsoft.EntityFrameworkCore;
using SmartFix.Application.Common.Interfaces;
using SmartFix.Application.Common.Models;
using SmartFix.Application.Common.Persistence;
using SmartFix.Application.DTOs;
using SmartFix.Domain.Entities;
using SmartFix.Domain.Enums;
using SmartFix.Domain.Exceptions;

namespace SmartFix.Application.Services;

public class ComplaintService
{
    public const int MaxEvidenceFiles = 5;
    private readonly IAppDbContext _db;
    private readonly ICurrentUser _user;
    private readonly IUploadProcessor _uploads;
    private readonly NotificationService _notifications;
    private readonly IAuditLogger _audit;
    private readonly BookingService _bookings;
    private readonly MessageService _messages;

    public ComplaintService(IAppDbContext db, ICurrentUser user, IUploadProcessor uploads, NotificationService notifications,
        IAuditLogger audit, BookingService bookings, MessageService messages)
    {
        _db = db;
        _user = user;
        _uploads = uploads;
        _notifications = notifications;
        _audit = audit;
        _bookings = bookings;
        _messages = messages;
    }

    private IQueryable<Complaint> BaseQuery() => _db.Complaints.Include(c => c.Evidence).Include(c => c.Responses).Include(c => c.Customer).Include(c => c.Technician).Include(c => c.Booking);

    /// <summary>Response thread with display names resolved per sender role (administrators are looked up by id).</summary>
    private async Task<IReadOnlyList<ComplaintResponseDto>> ResponsesAsync(Complaint c, CancellationToken ct)
    {
        var ordered = c.Responses.OrderBy(r => r.CreatedAt).ThenBy(r => r.Id).ToList();
        var adminIds = ordered.Where(r => r.SenderRole == UserRole.Admin).Select(r => r.SenderId).Distinct().ToArray();
        var admins = adminIds.Length == 0
            ? new Dictionary<int, string>()
            : await _db.Admins.AsNoTracking().Where(a => adminIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, a => a.FullName, ct);
        return ordered.Select(r => r.ToDto(r.SenderRole switch
        {
            UserRole.Technician => c.Technician?.FullName ?? string.Empty,
            UserRole.Customer => c.Customer?.FullName ?? string.Empty,
            _ => admins.TryGetValue(r.SenderId, out var name) ? name : "SmartFix"
        })).ToList();
    }

    public async Task<ComplaintDto> CreateAsync(CreateComplaintCommand cmd, IReadOnlyList<UploadedFile> files, CancellationToken ct = default)
    {
        if (files.Count > MaxEvidenceFiles) throw new BusinessRuleException(ErrorCodes.TooManyFiles, $"Attach at most {MaxEvidenceFiles} files.");
        var b = await _db.Bookings.Include(x => x.Customer).Include(x => x.Technician).FirstOrDefaultAsync(x => x.Id == cmd.BookingId, ct) ?? throw new NotFoundException("Booking", cmd.BookingId);
        if (_user.Role != UserRole.Customer || b.CustomerId != _user.Id) throw new ForbiddenException();
        if (b.Status is BookingStatus.REQUESTED or BookingStatus.DECLINED or BookingStatus.CANCELLED)
            throw new BusinessRuleException(ErrorCodes.InvalidStateTransition, "Complaints can only be filed for accepted bookings.");
        if (await _db.Complaints.AnyAsync(c => c.BookingId == b.Id && c.Status != ComplaintStatus.RESOLVED, ct))
            throw new ConflictException(ErrorCodes.OpenComplaintExists, "There is already an open complaint for this booking.");

        var stored = new List<ProcessedUpload>();
        foreach (var f in files) stored.Add(await _uploads.ProcessDocumentAsync(f.Content, f.FileName, f.Length, "complaint-evidence", ct));

        var c = new Complaint { BookingId = b.Id, CustomerId = b.CustomerId, TechnicianId = b.TechnicianId, Subject = cmd.Subject.Trim(), Description = cmd.Description.Trim() };
        foreach (var s in stored) c.Evidence.Add(new ComplaintEvidence { StoragePath = s.StoragePath, ContentType = s.ContentType, SizeBytes = s.SizeBytes, OriginalFileName = s.SafeFileName });
        _db.Complaints.Add(c);
        await _db.SaveChangesAsync(ct);
        await _notifications.NotifyAdminsAsync(NotificationType.ComplaintStatusUpdated, "Complaint", c.Id, new { complaintId = c.Id, bookingId = b.Id, status = c.Status.ToString() }, ct);
        c.Customer = b.Customer; c.Technician = b.Technician; c.Booking = b;
        return c.ToDto();
    }

    public async Task<PagedResult<ComplaintDto>> ListAsync(ComplaintStatus[]? statuses, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var q = BaseQuery().AsNoTracking().AsQueryable();
        q = _user.Role switch
        {
            UserRole.Customer => q.Where(c => c.CustomerId == _user.Id),
            UserRole.Technician => q.Where(c => c.TechnicianId == _user.Id),
            _ => q
        };
        if (statuses is { Length: > 0 }) q = q.Where(c => statuses.Contains(c.Status));
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            q = q.Where(c => c.Subject.Contains(s) || c.Customer.FullName.Contains(s) || c.Technician.FullName.Contains(s) || c.BookingId.ToString() == s);
        }
        var paged = await q.OrderBy(c => c.Status == ComplaintStatus.RESOLVED ? 1 : 0).ThenByDescending(c => c.CreatedAt).ToPagedResultAsync(page, pageSize, ct);
        return new PagedResult<ComplaintDto>(paged.Items.Select(c => c.ToDto()).ToList(), paged.Page, paged.PageSize, paged.TotalCount);
    }

    /// <summary>Detail view for any party of the complaint (customer, technician, administrator) including the response thread.</summary>
    public async Task<ComplaintDto> GetAsync(int id, CancellationToken ct = default)
    {
        var c = await BaseQuery().AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Complaint", id);
        EnsureCanView(c);
        return c.ToDto(await ResponsesAsync(c, ct));
    }

    public async Task<AdminComplaintDetailDto> GetAdminDetailAsync(int id, CancellationToken ct = default)
    {
        if (_user.Role != UserRole.Admin) throw new ForbiddenException();
        var c = await BaseQuery().AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Complaint", id);
        var booking = await _bookings.GetDetailAsync(c.BookingId, ct);
        var messages = await _messages.ListAsync(c.BookingId, null, 200, ct);
        return new AdminComplaintDetailDto(c.ToDto(await ResponsesAsync(c, ct)), booking, messages);
    }

    /// <summary>
    /// Appends a response to the complaint thread. Allowed for the technician the complaint is about, the customer
    /// who filed it and administrators — never for anybody else (a technician cannot respond to another technician's
    /// complaint). Responses are append-only and do not change the complaint status, resolution or decision; resolved
    /// complaints are closed for new responses.
    /// </summary>
    public async Task<ComplaintDto> AddResponseAsync(int id, CreateComplaintResponseRequest request, CancellationToken ct = default)
    {
        var content = (request.Content ?? string.Empty).Trim();
        if (content.Length < 5 || content.Length > 2000) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "The response must be 5–2000 characters.");
        var c = await BaseQuery().FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Complaint", id);
        EnsureCanView(c);
        if (c.Status == ComplaintStatus.RESOLVED) throw new BusinessRuleException(ErrorCodes.InvalidStateTransition, "Resolved complaints cannot receive new responses.");

        var response = new ComplaintResponse { ComplaintId = c.Id, SenderRole = _user.Role, SenderId = _user.Id, Content = content };
        c.Responses.Add(response);
        c.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("complaint.response", "Complaint", c.Id, new { responseId = response.Id, senderRole = _user.Role.ToString(), senderId = _user.Id }, ct);
        await _db.SaveChangesAsync(ct);

        var data = new { complaintId = c.Id, bookingId = c.BookingId, senderRole = _user.Role.ToString() };
        if (_user.Role != UserRole.Admin) await _notifications.NotifyAdminsAsync(NotificationType.ComplaintResponseAdded, "Complaint", c.Id, data, ct);
        if (_user.Role != UserRole.Customer) await _notifications.NotifyAsync(UserRole.Customer, c.CustomerId, NotificationType.ComplaintResponseAdded, "Complaint", c.Id, data, ct);
        if (_user.Role != UserRole.Technician) await _notifications.NotifyAsync(UserRole.Technician, c.TechnicianId, NotificationType.ComplaintResponseAdded, "Complaint", c.Id, data, ct);
        return c.ToDto(await ResponsesAsync(c, ct));
    }

    public async Task<ComplaintDto> SetStatusAsync(int id, ComplaintStatus status, CancellationToken ct = default)
    {
        if (_user.Role != UserRole.Admin) throw new ForbiddenException();
        if (status == ComplaintStatus.RESOLVED) throw new BusinessRuleException(ErrorCodes.InvalidStateTransition, "Use the resolve endpoint to resolve a complaint.");
        var c = await BaseQuery().FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Complaint", id);
        if (c.Status == ComplaintStatus.RESOLVED) throw new BusinessRuleException(ErrorCodes.InvalidStateTransition, "Resolved complaints cannot be reopened.");
        c.Status = status;
        c.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("complaint.status", "Complaint", c.Id, new { status = status.ToString() }, ct);
        await _notifications.NotifyAsync(UserRole.Customer, c.CustomerId, NotificationType.ComplaintStatusUpdated, "Complaint", c.Id, new { complaintId = c.Id, bookingId = c.BookingId, status = status.ToString() }, ct);
        return c.ToDto();
    }

    public async Task<ComplaintDto> ResolveAsync(int id, ResolveComplaintRequest request, CancellationToken ct = default)
    {
        if (_user.Role != UserRole.Admin) throw new ForbiddenException();
        if (string.IsNullOrWhiteSpace(request.Note) || request.Note.Trim().Length < 5) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "A resolution note is required.");
        if (!Enum.IsDefined(request.Action)) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "Invalid resolution action.");

        // Complaint, technician sanction, token revocation and audit row as one atomic unit, executed through the
        // execution strategy (see TransactionExtensions).
        var complaint = await _db.ExecuteInTransactionAsync(async token =>
        {
            var c = await BaseQuery().FirstOrDefaultAsync(x => x.Id == id, token) ?? throw new NotFoundException("Complaint", id);
            if (c.Status == ComplaintStatus.RESOLVED) throw new BusinessRuleException(ErrorCodes.InvalidStateTransition, "This complaint is already resolved.");

            decimal? refund = null;
            if (request.Action == ComplaintResolutionAction.REFUND)
            {
                if (request.RefundAmount is null || request.RefundAmount <= 0) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "A positive refund amount is required.");
                if (request.RefundAmount > c.Booking.TotalAmount) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "Refund cannot exceed the booking total.");
                refund = Math.Round(request.RefundAmount.Value, 2, MidpointRounding.AwayFromZero);
            }

            var technician = await _db.Technicians.FirstAsync(t => t.Id == c.TechnicianId, token);
            switch (request.Action)
            {
                case ComplaintResolutionAction.TECHNICIAN_PENALTY:
                    technician.PenaltyPoints += 1;
                    technician.UpdatedAt = DateTime.UtcNow;
                    break;
                case ComplaintResolutionAction.BLOCK_TECHNICIAN:
                    technician.Status = AccountStatus.Blocked;
                    technician.BlockReason = $"Complaint #{c.Id}: {request.Note.Trim()}";
                    technician.BlockedAt = DateTime.UtcNow;
                    technician.UpdatedAt = DateTime.UtcNow;
                    var tokens = await _db.RefreshTokens.Where(t => t.Role == UserRole.Technician && t.AccountId == technician.Id && t.RevokedAt == null).ToListAsync(token);
                    foreach (var t in tokens) { t.RevokedAt = DateTime.UtcNow; t.RevokeReason = "blocked"; }
                    break;
            }

            c.Status = ComplaintStatus.RESOLVED;
            c.ResolutionAction = request.Action;
            c.ResolutionNote = request.Note.Trim();
            c.RefundAmount = refund;
            c.ResolvedAt = DateTime.UtcNow;
            c.ResolvedByAdminId = _user.Id;
            c.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(token);
            await _audit.LogAsync("complaint.resolved", "Complaint", c.Id, new { bookingId = c.BookingId, action = request.Action.ToString(), refund, technicianId = c.TechnicianId }, token);
            return c;
        }, ct);

        var data = new { complaintId = complaint.Id, bookingId = complaint.BookingId, status = complaint.Status.ToString(), action = request.Action.ToString() };
        await _notifications.NotifyAsync(UserRole.Customer, complaint.CustomerId, NotificationType.ComplaintStatusUpdated, "Complaint", complaint.Id, data, ct);
        await _notifications.NotifyAsync(UserRole.Technician, complaint.TechnicianId, NotificationType.ComplaintStatusUpdated, "Complaint", complaint.Id, data, ct);
        return complaint.ToDto();
    }

    private void EnsureCanView(Complaint c)
    {
        var ok = _user.Role switch
        {
            UserRole.Admin => true,
            UserRole.Customer => c.CustomerId == _user.Id,
            UserRole.Technician => c.TechnicianId == _user.Id,
            _ => false
        };
        if (!ok) throw new ForbiddenException();
    }
}
