using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SmartFix.Application.Common.Interfaces;
using SmartFix.Application.Common.Models;
using SmartFix.Application.Common.Persistence;
using SmartFix.Application.DTOs;
using SmartFix.Domain.Entities;
using SmartFix.Domain.Enums;
using SmartFix.Domain.Exceptions;
using SmartFix.Domain.Services;

namespace SmartFix.Application.Services;

public class BookingService
{
    public const int MaxWorkPhotosPerUpload = 5;
    public const int MaxWorkPhotosPerType = 10;

    private readonly IAppDbContext _db;
    private readonly ICurrentUser _user;
    private readonly PricingService _pricing;
    private readonly IPlatformSettingsProvider _settings;
    private readonly NotificationService _notifications;
    private readonly IRealtimeNotifier _realtime;
    private readonly IUploadProcessor _uploads;
    private readonly IAuditLogger _audit;
    private readonly ILogger<BookingService> _logger;
    private readonly PayoutService _payouts;

    public BookingService(IAppDbContext db, ICurrentUser user, PricingService pricing, IPlatformSettingsProvider settings,
        NotificationService notifications, IRealtimeNotifier realtime, IUploadProcessor uploads, IAuditLogger audit, ILogger<BookingService> logger, PayoutService payouts)
    {
        _payouts = payouts;
        _db = db;
        _user = user;
        _pricing = pricing;
        _settings = settings;
        _notifications = notifications;
        _realtime = realtime;
        _uploads = uploads;
        _audit = audit;
        _logger = logger;
    }

    // ------------------------------------------------------------------ queries

    private IQueryable<Booking> BaseQuery() => _db.Bookings
        .Include(b => b.Customer)
        .Include(b => b.Technician)
        .Include(b => b.Payment).ThenInclude(p => p!.Proofs)
        .Include(b => b.ServiceRequest).ThenInclude(r => r.Area)
        .Include(b => b.ServiceRequest).ThenInclude(r => r.Governorate)
        .Include(b => b.ServiceRequest).ThenInclude(r => r.Category);

    public async Task<PagedResult<BookingSummaryDto>> ListAsync(BookingStatus[]? statuses, int? technicianId, int? customerId, string? search, bool activeOnly, int page, int pageSize, CancellationToken ct = default)
    {
        var q = BaseQuery().AsNoTracking().AsQueryable();
        switch (_user.Role)
        {
            case UserRole.Customer: q = q.Where(b => b.CustomerId == _user.Id); break;
            case UserRole.Technician: q = q.Where(b => b.TechnicianId == _user.Id); break;
            case UserRole.Admin:
                if (technicianId is not null) q = q.Where(b => b.TechnicianId == technicianId);
                if (customerId is not null) q = q.Where(b => b.CustomerId == customerId);
                break;
        }
        if (statuses is { Length: > 0 }) q = q.Where(b => statuses.Contains(b.Status));
        if (activeOnly) q = q.Where(b => BookingStateMachine.ActiveStatuses.Contains(b.Status) || b.Status == BookingStatus.REQUESTED);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            q = q.Where(b => b.ServiceNameEn.Contains(s) || b.ServiceNameAr.Contains(s) || b.Customer.FullName.Contains(s) || b.Technician.FullName.Contains(s) || b.Id.ToString() == s);
        }
        var paged = await q.OrderByDescending(b => b.CreatedAt).ToPagedResultAsync(page, pageSize, ct);
        var ids = paged.Items.Select(b => b.Id).ToList();
        var openComplaints = await _db.Complaints.Where(c => ids.Contains(c.BookingId) && c.Status != ComplaintStatus.RESOLVED).Select(c => c.BookingId).ToListAsync(ct);
        return new PagedResult<BookingSummaryDto>(paged.Items.Select(b => b.ToSummary(_user.Role, openComplaints.Contains(b.Id))).ToList(), paged.Page, paged.PageSize, paged.TotalCount);
    }

    public async Task<BookingDetailDto> GetDetailAsync(int id, CancellationToken ct = default)
    {
        var b = await BaseQuery().AsNoTracking()
            .Include(x => x.WorkPhotos)
            .Include(x => x.Review).ThenInclude(r => r!.Customer)
            .Include(x => x.ServiceRequest).ThenInclude(r => r.Images)
            .Include(x => x.Complaints).ThenInclude(c => c.Evidence)
            .FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Booking", id);
        EnsureParty(b);
        return await ToDetailAsync(b, ct);
    }

    public async Task<BookingDetailDto> ToDetailAsync(Booking b, CancellationToken ct)
    {
        var settings = await _settings.GetAsync(ct);
        var hasOpenComplaint = b.Complaints.Any(c => c.Status != ComplaintStatus.RESOLVED);
        var canClose = b.Status == BookingStatus.COMPLETED && b.Payment?.Status == PaymentStatus.PAID && !hasOpenComplaint;
        PaymentInstructionsDto? instructions = b.Payment is null || b.Payment.Status == PaymentStatus.PAID ? null : PaymentService.BuildInstructions(b.Payment.Method, settings);
        var canConfirmCash = _user.Role == UserRole.Technician && b.TechnicianId == _user.Id && b.Payment is { Method: PaymentMethod.CASH } && b.Payment.Status != PaymentStatus.PAID
                             && b.Status is BookingStatus.ARRIVED or BookingStatus.IN_PROGRESS;
        var nextStepBlocked = NextStepBlockedCode(b);
        var review = b.Review;
        if (review is not null) review.Booking = b;
        foreach (var c in b.Complaints) { c.Booking = b; c.Customer = b.Customer; c.Technician = b.Technician; }

        return new BookingDetailDto(b.Id, b.Status, b.ServiceRequestId, b.ServiceNameAr, b.ServiceNameEn,
            b.ServiceRequest.Category?.NameAr ?? string.Empty, b.ServiceRequest.Category?.NameEn ?? string.Empty, b.ServiceRequest.Description,
            Mappers.CustomerParty(b.Customer, b.Status, _user.Role), Mappers.TechnicianParty(b.Technician, b.Status, _user.Role),
            Mappers.QuoteFromBooking(b), b.ServiceRequest.Address, b.ServiceRequest.Governorate?.NameAr ?? string.Empty, b.ServiceRequest.Governorate?.NameEn ?? string.Empty,
            b.ServiceRequest.Area?.NameAr ?? string.Empty, b.ServiceRequest.Area?.NameEn ?? string.Empty, b.ServiceRequest.Latitude, b.ServiceRequest.Longitude,
            b.ServiceRequest.PreferredDate, b.AcceptedAt, b.DeclinedAt, b.DeclineReason, b.CancelledAt, b.CancelReason, b.OnTheWayAt, b.ArrivedAt, b.StartedAt,
            b.CompletedAt, b.ClosedAt, b.TrackingActive, b.TrackingConsentAt,
            b.WorkPhotos.OrderBy(p => p.CreatedAt).Select(p => p.ToDto()).ToList(),
            b.ServiceRequest.Images.Select(i => new FileRefDto(i.Id, FileUrls.RequestImage(i.Id), null, i.ContentType, i.CreatedAt)).ToList(),
            b.Payment?.ToDto(instructions, b), review?.ToDto(), b.Complaints.OrderByDescending(c => c.CreatedAt).Select(c => c.ToDto()).ToList(),
            hasOpenComplaint, canClose, BookingStateMachine.AllowedTargets(b.Status, _user.Role).ToList(), canConfirmCash, nextStepBlocked, b.CreatedAt);
    }

    /// <summary>Why the technician's next transition would be refused by the payment gate (null when allowed).</summary>
    private static string? NextStepBlockedCode(Booking b)
    {
        if (b.Payment is null) return null;
        var next = BookingStateMachine.AllowedTargets(b.Status, UserRole.Technician).FirstOrDefault(t => t != BookingStatus.DECLINED);
        if (next == default) return null;
        try { PaymentStateMachine.EnsureBookingTransitionAllowed(next, b.Payment.Method, b.Payment.Status); return null; }
        catch (BusinessRuleException ex) { return ex.Code; }
    }

    /// <summary>A technician cannot hold two active bookings that start in the same slot.</summary>
    public static async Task EnsureNoTechnicianConflictAsync(IAppDbContext db, int technicianId, DateTime preferredUtc, int? exceptBookingId, CancellationToken ct)
    {
        var conflict = await db.Bookings.AnyAsync(b => b.TechnicianId == technicianId && b.Id != exceptBookingId
                                                       && BookingStateMachine.ActiveStatuses.Contains(b.Status)
                                                       && b.ServiceRequest.PreferredDate == preferredUtc, ct);
        if (conflict) throw new ConflictException(ErrorCodes.ScheduleConflict, "The technician already has a booking at this time.");
    }

    // ------------------------------------------------------------------ customer: create / cancel

    public async Task<BookingDetailDto> CreateAsync(CreateBookingRequest request, CancellationToken ct = default)
    {
        var sr = await _db.ServiceRequests.Include(r => r.Service).Include(r => r.Bookings)
                     .FirstOrDefaultAsync(r => r.Id == request.ServiceRequestId, ct) ?? throw new NotFoundException("ServiceRequest", request.ServiceRequestId);
        if (sr.CustomerId != _user.Id) throw new ForbiddenException();
        if (sr.Status != ServiceRequestStatus.Open) throw new BusinessRuleException(ErrorCodes.RequestAlreadyBooked, "This request is no longer open.");
        if (sr.Bookings.Any(b => b.Status == BookingStatus.REQUESTED || BookingStateMachine.ActiveStatuses.Contains(b.Status) || b.Status is BookingStatus.COMPLETED or BookingStatus.CLOSED))
            throw new BusinessRuleException(ErrorCodes.RequestAlreadyBooked, "This request already has a pending or active booking.");
        if (!sr.Service.IsActive) throw new BusinessRuleException(ErrorCodes.ServiceInactive, "This service is no longer available.");

        var technician = await TechnicianSuggestionService.EligibleTechnicians(_db.Technicians).Include(t => t.Skills)
                             .FirstOrDefaultAsync(t => t.Id == request.TechnicianId, ct)
                         ?? throw new BusinessRuleException(ErrorCodes.TechnicianNotEligible, "This technician is not available for bookings.");
        // Outstanding commission (cash jobs) blocks NEW work for the technician; the customer gets a specific code.
        if (await CommissionSettlementService.WithoutOutstandingDebt(_db.Technicians.Where(t => t.Id == technician.Id), _db.CommissionDebts).AnyAsync(ct) == false)
            throw new BusinessRuleException(ErrorCodes.CommissionDebtOutstanding, "This technician cannot take new bookings until the outstanding platform commission is settled.");
        if (!technician.Skills.Any(s => s.ServiceCategoryId == sr.CategoryId))
            throw new BusinessRuleException(ErrorCodes.TechnicianNotEligible, "This technician does not offer the requested service category.");

        var settings = await _settings.GetAsync(ct);
        var active = await CountActiveAsync(technician.Id, ct);
        if (active >= settings.MaxActiveBookingsPerTechnician)
            throw new BusinessRuleException(ErrorCodes.TechnicianBookingLimitReached, "This technician has reached the maximum number of active bookings.");
        // The appointment must still be valid when the booking is created (requests can be days old).
        CairoTime.EnsureValidAppointmentUtc(sr.PreferredDate);
        await EnsureNoTechnicianConflictAsync(_db, technician.Id, sr.PreferredDate, null, ct);

        // Financial snapshot: computed on the server from the catalog price at this moment and frozen on the booking.
        var quote = await _pricing.QuoteAsync(sr.Service, sr.Quantity, sr.IsUrgent, ct);

        var booking = new Booking
        {
            ServiceRequestId = sr.Id, CustomerId = sr.CustomerId, TechnicianId = technician.Id, Status = BookingStatus.REQUESTED,
            ServiceId = sr.ServiceId, ServiceNameAr = sr.Service.NameAr, ServiceNameEn = sr.Service.NameEn,
            PricingUnit = quote.PricingUnit, UnitPrice = quote.UnitPrice, Quantity = quote.Quantity, BaseAmount = quote.BaseAmount,
            IsUrgent = quote.IsUrgent, UrgentRate = quote.UrgentRate, UrgentFee = quote.UrgentFee, TotalAmount = quote.TotalAmount,
            CommissionRate = quote.CommissionRate, CommissionAmount = quote.CommissionAmount, TechnicianPayout = quote.TechnicianPayout, Currency = quote.Currency
        };
        _db.Bookings.Add(booking);
        await _db.SaveChangesAsync(ct);

        await _notifications.NotifyAsync(UserRole.Technician, technician.Id, NotificationType.BookingRequested, "Booking", booking.Id,
            new { bookingId = booking.Id, serviceNameAr = booking.ServiceNameAr, serviceNameEn = booking.ServiceNameEn }, ct);
        return await GetDetailAsync(booking.Id, ct);
    }

    public async Task<BookingDetailDto> CancelAsync(int id, string? reason, CancellationToken ct = default)
    {
        var b = await _db.Bookings.Include(x => x.ServiceRequest).FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Booking", id);
        if (_user.Role != UserRole.Customer || b.CustomerId != _user.Id) throw new ForbiddenException();
        BookingStateMachine.EnsureTransition(b.Status, BookingStatus.CANCELLED, UserRole.Customer, true, true);
        b.Status = BookingStatus.CANCELLED;
        b.CancelledAt = DateTime.UtcNow;
        b.CancelReason = Trim(reason, 500);
        b.TrackingActive = false;
        b.UpdatedAt = DateTime.UtcNow;
        b.ServiceRequest.Status = ServiceRequestStatus.Open;
        await SaveWithConcurrencyAsync(ct);
        await _notifications.NotifyAsync(UserRole.Technician, b.TechnicianId, NotificationType.BookingCancelled, "Booking", b.Id, new { bookingId = b.Id, serviceNameAr = b.ServiceNameAr, serviceNameEn = b.ServiceNameEn }, ct);
        await BroadcastAsync(b, ct);
        return await GetDetailAsync(id, ct);
    }

    // ------------------------------------------------------------------ technician: accept / decline / progress

    public async Task<BookingDetailDto> AcceptAsync(int id, CancellationToken ct = default)
    {
        var settings = await _settings.GetAsync(ct);
        // Acceptance, request status, technician stamp and the initial payment row are one atomic unit, executed
        // through the execution strategy (see TransactionExtensions).
        var b = await _db.ExecuteInTransactionAsync(async token =>
        {
            var booking = await _db.Bookings.Include(x => x.ServiceRequest).Include(x => x.Technician).FirstOrDefaultAsync(x => x.Id == id, token)
                          ?? throw new NotFoundException("Booking", id);
            if (_user.Role != UserRole.Technician || booking.TechnicianId != _user.Id) throw new ForbiddenException();
            BookingStateMachine.EnsureTransition(booking.Status, BookingStatus.ACCEPTED, UserRole.Technician, true, true);

            var t = booking.Technician;
            if (t.VerificationStatus != VerificationStatus.Verified || t.Status != AccountStatus.Active || t.DeletedAt is not null)
                throw new BusinessRuleException(ErrorCodes.TechnicianNotVerified, "Your account is not eligible to accept bookings.");

            // Outstanding cash commission blocks NEW work (active jobs can still be finished).
            var outstandingDebts = await _db.CommissionDebts.Where(d => d.TechnicianId == t.Id && d.Status == CommissionDebtStatus.OUTSTANDING).ToListAsync(token);
            var outstanding = CommissionLedger.Outstanding(outstandingDebts);
            if (outstanding > 0m)
                throw new BusinessRuleException(ErrorCodes.CommissionDebtOutstanding,
                    $"Outstanding platform commission of {outstanding:0.00} EGP must be settled and verified before accepting new jobs.", new { outstanding });

            var active = await CountActiveAsync(t.Id, token);
            if (active >= settings.MaxActiveBookingsPerTechnician)
                throw new BusinessRuleException(ErrorCodes.TechnicianBookingLimitReached, $"You already have {active} active bookings (limit {settings.MaxActiveBookingsPerTechnician}).");
            await EnsureNoTechnicianConflictAsync(_db, t.Id, booking.ServiceRequest.PreferredDate, booking.Id, token);

            booking.Status = BookingStatus.ACCEPTED;
            booking.AcceptedAt = DateTime.UtcNow;
            booking.UpdatedAt = DateTime.UtcNow;
            booking.ServiceRequest.Status = ServiceRequestStatus.Booked;
            booking.ServiceRequest.UpdatedAt = DateTime.UtcNow;
            // Rotating the stamp forces concurrent acceptances by the same technician to conflict, so the
            // active-booking limit cannot be bypassed by parallel requests.
            t.ConcurrencyStamp = Guid.NewGuid().ToString("N");
            t.UpdatedAt = DateTime.UtcNow;

            if (booking.Payment is null && !await _db.Payments.AnyAsync(p => p.BookingId == booking.Id, token))
            {
                _db.Payments.Add(new Payment { BookingId = booking.Id, Method = PaymentMethod.CASH, Status = PaymentStatus.PENDING_PAYMENT, Amount = booking.TotalAmount, Currency = booking.Currency });
            }

            await SaveWithConcurrencyAsync(token);
            return booking;
        }, ct);

        await _notifications.NotifyAsync(UserRole.Customer, b.CustomerId, NotificationType.BookingAccepted, "Booking", b.Id, new { bookingId = b.Id, serviceNameAr = b.ServiceNameAr, serviceNameEn = b.ServiceNameEn }, ct);
        await BroadcastAsync(b, ct);
        return await GetDetailAsync(id, ct);
    }

    public async Task<BookingDetailDto> DeclineAsync(int id, string? reason, CancellationToken ct = default)
    {
        var b = await _db.Bookings.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Booking", id);
        if (_user.Role != UserRole.Technician || b.TechnicianId != _user.Id) throw new ForbiddenException();
        BookingStateMachine.EnsureTransition(b.Status, BookingStatus.DECLINED, UserRole.Technician, true, true);
        b.Status = BookingStatus.DECLINED;
        b.DeclinedAt = DateTime.UtcNow;
        b.DeclineReason = Trim(reason, 500);
        b.UpdatedAt = DateTime.UtcNow;
        await SaveWithConcurrencyAsync(ct);
        await _notifications.NotifyAsync(UserRole.Customer, b.CustomerId, NotificationType.BookingDeclined, "Booking", b.Id, new { bookingId = b.Id, serviceNameAr = b.ServiceNameAr, serviceNameEn = b.ServiceNameEn, serviceRequestId = b.ServiceRequestId }, ct);
        await BroadcastAsync(b, ct);
        return await GetDetailAsync(id, ct);
    }

    public async Task<BookingDetailDto> ChangeStatusAsync(int id, BookingStatus target, CancellationToken ct = default)
    {
        var b = await _db.Bookings.Include(x => x.WorkPhotos).Include(x => x.ServiceRequest).Include(x => x.Payment).FirstOrDefaultAsync(x => x.Id == id, ct)
                ?? throw new NotFoundException("Booking", id);
        if (_user.Role != UserRole.Technician || b.TechnicianId != _user.Id) throw new ForbiddenException();
        if (target is BookingStatus.ACCEPTED or BookingStatus.DECLINED or BookingStatus.CANCELLED or BookingStatus.CLOSED)
            throw new BusinessRuleException(ErrorCodes.InvalidStateTransition, "Use the dedicated endpoint for this transition.");

        var hasBefore = b.WorkPhotos.Any(p => p.Type == WorkPhotoType.BEFORE);
        var hasAfter = b.WorkPhotos.Any(p => p.Type == WorkPhotoType.AFTER);
        BookingStateMachine.EnsureTransition(b.Status, target, UserRole.Technician, hasBefore, hasAfter);
        // Payment gate: electronic payments must be verified before departing; nothing completes unpaid.
        PaymentStateMachine.EnsureBookingTransitionAllowed(target, b.Payment?.Method, b.Payment?.Status);

        var now = DateTime.UtcNow;
        b.Status = target;
        b.UpdatedAt = now;
        var type = NotificationType.BookingStatusChanged;
        switch (target)
        {
            case BookingStatus.ON_THE_WAY:
                b.OnTheWayAt = now;
                type = NotificationType.TechnicianOnTheWay;
                break;
            case BookingStatus.ARRIVED:
                b.ArrivedAt = now;
                StopTracking(b);
                break;
            case BookingStatus.IN_PROGRESS:
                b.StartedAt = now;
                break;
            case BookingStatus.COMPLETED:
                b.CompletedAt = now;
                StopTracking(b);
                b.ServiceRequest.Status = ServiceRequestStatus.Completed;
                // Electronic earnings become payable only now (payment verified AND service completed).
                if (b.Payment is not null) await _payouts.SyncPayoutAsync(b, b.Payment, ct);
                break;
        }
        await SaveWithConcurrencyAsync(ct);
        await _notifications.NotifyAsync(UserRole.Customer, b.CustomerId, type, "Booking", b.Id, new { bookingId = b.Id, status = target.ToString(), serviceNameAr = b.ServiceNameAr, serviceNameEn = b.ServiceNameEn }, ct);
        await BroadcastAsync(b, ct);
        return await GetDetailAsync(id, ct);
    }

    public async Task<IReadOnlyList<WorkPhotoDto>> UploadWorkPhotosAsync(int id, WorkPhotoType type, IReadOnlyList<UploadedFile> files, CancellationToken ct = default)
    {
        if (files.Count == 0) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "At least one photo is required.");
        if (files.Count > MaxWorkPhotosPerUpload) throw new BusinessRuleException(ErrorCodes.TooManyFiles, $"Upload at most {MaxWorkPhotosPerUpload} photos at once.");
        var b = await _db.Bookings.Include(x => x.WorkPhotos).FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Booking", id);
        if (_user.Role != UserRole.Technician || b.TechnicianId != _user.Id) throw new ForbiddenException();

        var allowed = type == WorkPhotoType.BEFORE
            ? b.Status is BookingStatus.ARRIVED or BookingStatus.IN_PROGRESS
            : b.Status is BookingStatus.IN_PROGRESS;
        if (!allowed) throw new BusinessRuleException(ErrorCodes.InvalidStateTransition, $"{type} photos cannot be uploaded while the booking is {b.Status}.");
        if (b.WorkPhotos.Count(p => p.Type == type) + files.Count > MaxWorkPhotosPerType)
            throw new BusinessRuleException(ErrorCodes.TooManyFiles, $"At most {MaxWorkPhotosPerType} {type} photos per booking.");

        var created = new List<WorkPhoto>();
        foreach (var f in files)
        {
            var stored = await _uploads.ProcessImageAsync(f.Content, f.FileName, f.Length, "work-photos", ct);
            var photo = new WorkPhoto { BookingId = b.Id, Type = type, StoragePath = stored.StoragePath, ContentType = stored.ContentType, SizeBytes = stored.SizeBytes };
            _db.WorkPhotos.Add(photo);
            created.Add(photo);
        }
        await _db.SaveChangesAsync(ct);
        return created.Select(p => p.ToDto()).ToList();
    }

    // ------------------------------------------------------------------ tracking consent

    public async Task<BookingDetailDto> SetTrackingConsentAsync(int id, bool enabled, CancellationToken ct = default)
    {
        var b = await _db.Bookings.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Booking", id);
        if (_user.Role != UserRole.Technician || b.TechnicianId != _user.Id) throw new ForbiddenException();
        if (enabled)
        {
            if (!BookingStateMachine.TrackingStatuses.Contains(b.Status))
                throw new BusinessRuleException(ErrorCodes.TrackingNotAllowed, "Location sharing is only available while on the way.");
            b.TrackingConsentAt = DateTime.UtcNow;
            b.TrackingActive = true;
            b.TrackingStoppedAt = null;
        }
        else
        {
            StopTracking(b);
        }
        b.UpdatedAt = DateTime.UtcNow;
        await SaveWithConcurrencyAsync(ct);
        await _realtime.NotifyTrackingGroupAsync(b.Id, "TrackingStateChanged", new { bookingId = b.Id, trackingActive = b.TrackingActive }, ct);
        return await GetDetailAsync(id, ct);
    }

    /// <summary>Called when a technician logs out: stops every active tracking session they own.</summary>
    public async Task StopAllTrackingForTechnicianAsync(int technicianId, CancellationToken ct = default)
    {
        var list = await _db.Bookings.Where(b => b.TechnicianId == technicianId && b.TrackingActive).ToListAsync(ct);
        foreach (var b in list) StopTracking(b);
        if (list.Count > 0) await _db.SaveChangesAsync(ct);
        foreach (var b in list) await _realtime.NotifyTrackingGroupAsync(b.Id, "TrackingStateChanged", new { bookingId = b.Id, trackingActive = false }, ct);
    }

    // ------------------------------------------------------------------ admin: close

    public async Task<BookingDetailDto> CloseAsync(int id, CancellationToken ct = default)
    {
        if (_user.Role != UserRole.Admin) throw new ForbiddenException();
        var b = await _db.Bookings.Include(x => x.Payment).Include(x => x.Complaints).FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Booking", id);
        if (b.Status != BookingStatus.COMPLETED) throw new BusinessRuleException(ErrorCodes.BookingNotCompleted, "Only completed bookings can be closed.");
        if (b.Payment?.Status != PaymentStatus.PAID) throw new BusinessRuleException(ErrorCodes.PaymentNotConfirmed, "Payment must be completed (cash received or transfer verified) before closing the booking.");
        if (b.Complaints.Any(c => c.Status != ComplaintStatus.RESOLVED)) throw new BusinessRuleException(ErrorCodes.OpenComplaintExists, "Resolve open complaints before closing the booking.");
        BookingStateMachine.EnsureTransition(b.Status, BookingStatus.CLOSED, UserRole.Admin, true, true);

        b.Status = BookingStatus.CLOSED;
        b.ClosedAt = DateTime.UtcNow;
        b.ClosedByAdminId = _user.Id;
        b.UpdatedAt = DateTime.UtcNow;
        await SaveWithConcurrencyAsync(ct);
        await _audit.LogAsync("booking.closed", "Booking", b.Id, new { b.TotalAmount, b.Currency }, ct);
        var data = new { bookingId = b.Id, serviceNameAr = b.ServiceNameAr, serviceNameEn = b.ServiceNameEn };
        await _notifications.NotifyAsync(UserRole.Customer, b.CustomerId, NotificationType.BookingClosed, "Booking", b.Id, data, ct);
        await _notifications.NotifyAsync(UserRole.Technician, b.TechnicianId, NotificationType.BookingClosed, "Booking", b.Id, data, ct);
        await BroadcastAsync(b, ct);
        return await GetDetailAsync(id, ct);
    }

    // ------------------------------------------------------------------ helpers

    public Task<int> CountActiveAsync(int technicianId, CancellationToken ct) =>
        _db.Bookings.CountAsync(b => b.TechnicianId == technicianId && BookingStateMachine.ActiveStatuses.Contains(b.Status), ct);

    private static void StopTracking(Booking b)
    {
        if (!b.TrackingActive) return;
        b.TrackingActive = false;
        b.TrackingStoppedAt = DateTime.UtcNow;
    }

    private async Task SaveWithConcurrencyAsync(CancellationToken ct)
    {
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            _logger.LogWarning(ex, "Concurrency conflict while updating booking");
            throw new ConflictException(ErrorCodes.ConcurrencyConflict, "The booking was modified by another request. Please retry.");
        }
    }

    private async Task BroadcastAsync(Booking b, CancellationToken ct)
    {
        try
        {
            await _realtime.NotifyBookingGroupAsync(b.Id, "BookingUpdated", new { bookingId = b.Id, status = b.Status.ToString() }, ct);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Booking broadcast failed");
        }
    }

    private void EnsureParty(Booking b)
    {
        var ok = _user.Role switch
        {
            UserRole.Admin => true,
            UserRole.Customer => b.CustomerId == _user.Id,
            UserRole.Technician => b.TechnicianId == _user.Id,
            _ => false
        };
        if (!ok) throw new ForbiddenException();
    }

    public static bool IsParty(Booking b, ICurrentUser user) => user.Role switch
    {
        UserRole.Admin => true,
        UserRole.Customer => b.CustomerId == user.Id,
        UserRole.Technician => b.TechnicianId == user.Id,
        _ => false
    };

    private static string? Trim(string? s, int max) => string.IsNullOrWhiteSpace(s) ? null : s.Trim().Length <= max ? s.Trim() : s.Trim()[..max];
}
