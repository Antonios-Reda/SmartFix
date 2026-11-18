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

public class ServiceRequestService
{
    public const int MaxImages = 5;
    private readonly IAppDbContext _db;
    private readonly ICurrentUser _user;
    private readonly PricingService _pricing;
    private readonly IUploadProcessor _uploads;
    private readonly AiAnalysisService _ai;
    private readonly ILogger<ServiceRequestService> _logger;
    private readonly NotificationService _notifications;

    public ServiceRequestService(IAppDbContext db, ICurrentUser user, PricingService pricing, IUploadProcessor uploads,
        AiAnalysisService ai, ILogger<ServiceRequestService> logger, NotificationService notifications)
    {
        _notifications = notifications;
        _db = db;
        _user = user;
        _pricing = pricing;
        _uploads = uploads;
        _ai = ai;
        _logger = logger;
    }

    public async Task<ServiceRequestDetailDto> CreateAsync(CreateServiceRequestCommand cmd, IReadOnlyList<UploadedFile> images, CancellationToken ct = default)
    {
        if (images.Count > MaxImages) throw new BusinessRuleException(ErrorCodes.TooManyFiles, $"You can upload up to {MaxImages} images.");

        var service = await _db.Services.Include(s => s.Category).FirstOrDefaultAsync(s => s.Id == cmd.ServiceId, ct)
                      ?? throw new NotFoundException("Service", cmd.ServiceId);
        if (!service.IsActive || !service.Category.IsActive)
            throw new BusinessRuleException(ErrorCodes.ServiceInactive, "This service is not currently available.");

        var area = await _db.Areas.FirstOrDefaultAsync(a => a.Id == cmd.AreaId, ct) ?? throw new NotFoundException("Area", cmd.AreaId);
        if (area.GovernorateId != cmd.GovernorateId)
            throw new BusinessRuleException(ErrorCodes.AreaMismatch, "The selected area does not belong to the selected governorate.");

        if (cmd.Latitude is not null || cmd.Longitude is not null)
        {
            if (cmd.Latitude is null || cmd.Longitude is null || !GeoMath.IsValidLatitude((double)cmd.Latitude) || !GeoMath.IsValidLongitude((double)cmd.Longitude))
                throw new BusinessRuleException(ErrorCodes.InvalidCoordinates, "Invalid map coordinates.");
        }

        // Schedule rules are evaluated in Cairo wall-clock time against the SERVER clock (never the browser's).
        var preferredUtc = DateTime.SpecifyKind(cmd.PreferredDate.Kind == DateTimeKind.Local ? cmd.PreferredDate.ToUniversalTime() : cmd.PreferredDate, DateTimeKind.Utc);
        CairoTime.EnsureValidAppointmentUtc(preferredUtc);
        await EnsureNoCustomerConflictAsync(_user.Id, preferredUtc, null, ct);

        var quantity = service.PricingUnit == PricingUnit.FIXED ? 1m : cmd.Quantity;
        // Validates quantity/price rules (throws stable error codes) and produces the estimate shown to the customer.
        await _pricing.QuoteAsync(service, quantity, cmd.IsUrgent, ct);

        var stored = new List<ProcessedUpload>();
        foreach (var img in images)
            stored.Add(await _uploads.ProcessImageAsync(img.Content, img.FileName, img.Length, "request-images", ct));

        // Request + image rows as one atomic unit, executed through the execution strategy (see TransactionExtensions).
        var request = await _db.ExecuteInTransactionAsync(async token =>
        {
            var created = new ServiceRequest
            {
                CustomerId = _user.Id,
                ServiceId = service.Id,
                CategoryId = service.CategoryId,
                Description = cmd.Description.Trim(),
                GovernorateId = cmd.GovernorateId,
                AreaId = cmd.AreaId,
                Address = cmd.Address.Trim(),
                Latitude = cmd.Latitude,
                Longitude = cmd.Longitude,
                PreferredDate = preferredUtc,
                IsUrgent = cmd.IsUrgent,
                Quantity = quantity
            };
            foreach (var f in stored)
                created.Images.Add(new RequestImage { StoragePath = f.StoragePath, ContentType = f.ContentType, SizeBytes = f.SizeBytes });
            _db.ServiceRequests.Add(created);
            await _db.SaveChangesAsync(token);
            return created;
        }, ct);

        // AI analysis is best-effort and must never block or fail the request itself.
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(20));
            await _ai.AnalyzeAsync(request.Id, timeout.Token);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "AI analysis failed for request {RequestId}", request.Id);
        }

        return await GetDetailAsync(request.Id, ct);
    }

    public async Task<PagedResult<ServiceRequestSummaryDto>> ListMineAsync(ServiceRequestStatus? status, int page, int pageSize, CancellationToken ct = default)
    {
        var q = _db.ServiceRequests.AsNoTracking()
            .Include(r => r.Service).Include(r => r.Category).Include(r => r.Governorate).Include(r => r.Area)
            .Include(r => r.Bookings)
            .Where(r => r.CustomerId == _user.Id);
        if (status is not null) q = q.Where(r => r.Status == status);
        var paged = await q.OrderByDescending(r => r.CreatedAt).ToPagedResultAsync(page, pageSize, ct);
        var items = new List<ServiceRequestSummaryDto>();
        foreach (var r in paged.Items) items.Add(await ToSummaryAsync(r, ct));
        return new PagedResult<ServiceRequestSummaryDto>(items, paged.Page, paged.PageSize, paged.TotalCount);
    }

    public async Task<ServiceRequestDetailDto> GetDetailAsync(int id, CancellationToken ct = default)
    {
        var r = await _db.ServiceRequests.AsNoTracking()
            .Include(x => x.Service).ThenInclude(s => s.Category)
            .Include(x => x.Governorate).Include(x => x.Area).Include(x => x.Images).Include(x => x.AiAnalysis)
            .Include(x => x.Bookings).ThenInclude(b => b.Technician)
            .Include(x => x.Bookings).ThenInclude(b => b.Customer)
            .Include(x => x.Bookings).ThenInclude(b => b.Payment)
            .FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("ServiceRequest", id);

        EnsureCanView(r);

        var quote = await SafeQuoteAsync(r, ct);
        var ai = await _ai.ToDtoAsync(r.AiAnalysis, r.CategoryId, ct);
        var bookings = r.Bookings.OrderByDescending(b => b.CreatedAt).Select(b =>
        {
            b.ServiceRequest = r;
            return b.ToSummary(_user.Role, false);
        }).ToList();

        return new ServiceRequestDetailDto(r.Id, r.Status, r.Service.ToDto(), r.Description, r.Governorate.ToDto(), r.Area.ToDto(), r.Address,
            r.Latitude, r.Longitude, r.PreferredDate, r.IsUrgent, r.Quantity, quote,
            r.Images.Select(i => new FileRefDto(i.Id, FileUrls.RequestImage(i.Id), null, i.ContentType, i.CreatedAt)).ToList(),
            ai, bookings, r.CreatedAt);
    }

    /// <summary>
    /// Customer moves the appointment. Allowed while the request is open or its booking has not started
    /// (REQUESTED / ACCEPTED); the same Cairo-time rules and conflict checks as creation apply.
    /// </summary>
    public async Task<ServiceRequestDetailDto> RescheduleAsync(int id, DateTime preferredDate, CancellationToken ct = default)
    {
        var r = await _db.ServiceRequests.Include(x => x.Bookings).FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("ServiceRequest", id);
        if (_user.Role != UserRole.Customer || r.CustomerId != _user.Id) throw new ForbiddenException();
        if (r.Status is not (ServiceRequestStatus.Open or ServiceRequestStatus.Booked))
            throw new BusinessRuleException(ErrorCodes.InvalidStateTransition, "Only open or booked requests can be rescheduled.");
        var blocking = r.Bookings.FirstOrDefault(b => b.Status is BookingStatus.ON_THE_WAY or BookingStatus.ARRIVED or BookingStatus.IN_PROGRESS or BookingStatus.COMPLETED or BookingStatus.CLOSED);
        if (blocking is not null)
            throw new BusinessRuleException(ErrorCodes.InvalidStateTransition, "The appointment can no longer be changed once the technician is on the way.", new { bookingStatus = blocking.Status.ToString() });

        var preferredUtc = DateTime.SpecifyKind(preferredDate.Kind == DateTimeKind.Local ? preferredDate.ToUniversalTime() : preferredDate, DateTimeKind.Utc);
        if (preferredUtc == r.PreferredDate) return await GetDetailAsync(id, ct); // idempotent no-op
        CairoTime.EnsureValidAppointmentUtc(preferredUtc);
        await EnsureNoCustomerConflictAsync(_user.Id, preferredUtc, r.Id, ct);
        var open = r.Bookings.Where(b => b.Status is BookingStatus.REQUESTED or BookingStatus.ACCEPTED).ToList();
        foreach (var b in open) await BookingService.EnsureNoTechnicianConflictAsync(_db, b.TechnicianId, preferredUtc, b.Id, ct);

        var previous = r.PreferredDate;
        r.PreferredDate = preferredUtc;
        r.UpdatedAt = DateTime.UtcNow;
        foreach (var b in open) b.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        foreach (var b in open)
            await _notifications.NotifyAsync(UserRole.Technician, b.TechnicianId, NotificationType.BookingStatusChanged, "Booking", b.Id,
                new { bookingId = b.Id, status = b.Status.ToString(), rescheduled = true, previousPreferredDate = previous, preferredDate = preferredUtc }, ct);
        return await GetDetailAsync(id, ct);
    }

    /// <summary>A customer cannot hold two open/booked requests in the same slot.</summary>
    private async Task EnsureNoCustomerConflictAsync(int customerId, DateTime preferredUtc, int? exceptRequestId, CancellationToken ct)
    {
        var conflict = await _db.ServiceRequests.AnyAsync(x => x.CustomerId == customerId && x.Id != exceptRequestId && x.PreferredDate == preferredUtc
                                                               && (x.Status == ServiceRequestStatus.Open || x.Status == ServiceRequestStatus.Booked), ct);
        if (conflict) throw new ConflictException(ErrorCodes.ScheduleConflict, "You already have a request scheduled at this time.");
    }

    public async Task CancelAsync(int id, CancellationToken ct = default)
    {
        var r = await _db.ServiceRequests.Include(x => x.Bookings).FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("ServiceRequest", id);
        if (r.CustomerId != _user.Id) throw new ForbiddenException();
        if (r.Bookings.Any(b => BookingStateMachine.ActiveStatuses.Contains(b.Status) || b.Status is BookingStatus.COMPLETED or BookingStatus.CLOSED))
            throw new BusinessRuleException(ErrorCodes.InvalidStateTransition, "A request with an active booking cannot be cancelled. Cancel the booking instead.");
        foreach (var b in r.Bookings.Where(b => b.Status == BookingStatus.REQUESTED))
        {
            b.Status = BookingStatus.CANCELLED;
            b.CancelledAt = DateTime.UtcNow;
            b.CancelReason = "request-cancelled";
        }
        r.Status = ServiceRequestStatus.Cancelled;
        r.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
    }

    public async Task<AiAnalysisDto?> ReanalyzeAsync(int id, CancellationToken ct = default)
    {
        var r = await _db.ServiceRequests.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("ServiceRequest", id);
        EnsureCanView(r);
        return await _ai.AnalyzeAsync(id, ct);
    }

    private void EnsureCanView(ServiceRequest r)
    {
        if (_user.Role == UserRole.Admin) return;
        if (_user.Role == UserRole.Customer && r.CustomerId == _user.Id) return;
        if (_user.Role == UserRole.Technician && r.Bookings.Any(b => b.TechnicianId == _user.Id)) return;
        throw new ForbiddenException();
    }

    private async Task<PriceQuoteDto> SafeQuoteAsync(ServiceRequest r, CancellationToken ct)
    {
        try
        {
            return (await _pricing.QuoteAsync(r.Service, r.Quantity, r.IsUrgent, ct)).ToDto();
        }
        catch (DomainException)
        {
            // Catalog may have changed since creation (e.g. deactivated price); show a zero estimate rather than failing.
            return new PriceQuoteDto(r.Service.PricingUnit, r.Service.BasePrice, r.Quantity, 0, r.IsUrgent, 0, 0, 0, 0, 0, 0, r.Service.Currency);
        }
    }

    private async Task<ServiceRequestSummaryDto> ToSummaryAsync(ServiceRequest r, CancellationToken ct)
    {
        var quote = await SafeQuoteAsync(r, ct);
        var active = r.Bookings.Where(b => b.Status != BookingStatus.DECLINED && b.Status != BookingStatus.CANCELLED).OrderByDescending(b => b.CreatedAt).FirstOrDefault();
        return new ServiceRequestSummaryDto(r.Id, r.Status, r.Service.NameAr, r.Service.NameEn, r.Category.NameAr, r.Category.NameEn,
            r.Governorate.NameAr, r.Governorate.NameEn, r.Area.NameAr, r.Area.NameEn, r.PreferredDate, r.IsUrgent, r.Quantity,
            r.Service.PricingUnit, quote.TotalAmount, quote.Currency, active?.Id, active?.Status, r.CreatedAt);
    }
}
