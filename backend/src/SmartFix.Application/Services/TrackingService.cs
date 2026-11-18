using Microsoft.EntityFrameworkCore;
using SmartFix.Application.Common.Interfaces;
using SmartFix.Application.DTOs;
using SmartFix.Domain.Entities;
using SmartFix.Domain.Enums;
using SmartFix.Domain.Exceptions;
using SmartFix.Domain.Services;

namespace SmartFix.Application.Services;

/// <summary>Validates and stores technician GPS updates and computes the customer-facing tracking snapshot.</summary>
public class TrackingService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUser _user;
    private readonly IPlatformSettingsProvider _settings;
    private readonly IRealtimeNotifier _realtime;

    public TrackingService(IAppDbContext db, ICurrentUser user, IPlatformSettingsProvider settings, IRealtimeNotifier realtime)
    {
        _db = db;
        _user = user;
        _settings = settings;
        _realtime = realtime;
    }

    public async Task<Booking> AuthorizeViewerAsync(int bookingId, CancellationToken ct = default)
    {
        var b = await _db.Bookings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == bookingId, ct) ?? throw new NotFoundException("Booking", bookingId);
        if (!BookingService.IsParty(b, _user)) throw new ForbiddenException();
        return b;
    }

    public async Task<LocationUpdateDto> UpdateLocationAsync(int bookingId, double latitude, double longitude, double? accuracyMeters, CancellationToken ct = default)
    {
        if (!GeoMath.IsValidLatitude(latitude) || !GeoMath.IsValidLongitude(longitude))
            throw new BusinessRuleException(ErrorCodes.InvalidCoordinates, "Invalid coordinates.");
        var b = await _db.Bookings.FirstOrDefaultAsync(x => x.Id == bookingId, ct) ?? throw new NotFoundException("Booking", bookingId);
        if (_user.Role != UserRole.Technician || b.TechnicianId != _user.Id) throw new ForbiddenException();
        if (!BookingStateMachine.TrackingStatuses.Contains(b.Status))
            throw new BusinessRuleException(ErrorCodes.TrackingNotAllowed, "Tracking is only allowed while the booking is ON_THE_WAY.");
        if (!b.TrackingActive || b.TrackingConsentAt is null)
            throw new BusinessRuleException(ErrorCodes.TrackingConsentRequired, "Location sharing consent is required.");

        var log = new LocationLog
        {
            BookingId = b.Id, TechnicianId = b.TechnicianId, Latitude = (decimal)Math.Round(latitude, 6), Longitude = (decimal)Math.Round(longitude, 6),
            AccuracyMeters = accuracyMeters is null ? null : (decimal)Math.Round(Math.Min(accuracyMeters.Value, 99999), 1), RecordedAt = DateTime.UtcNow
        };
        _db.LocationLogs.Add(log);
        await _db.SaveChangesAsync(ct);

        var dto = new LocationUpdateDto(b.Id, (double)log.Latitude, (double)log.Longitude, (double?)log.AccuracyMeters, log.RecordedAt);
        // Only members of the booking's tracking group (customer / technician / admin support) receive this.
        await _realtime.NotifyTrackingGroupAsync(b.Id, "LocationUpdated", dto, ct);
        return dto;
    }

    public async Task<TrackingSnapshotDto> GetSnapshotAsync(int bookingId, CancellationToken ct = default)
    {
        var b = await _db.Bookings.AsNoTracking().Include(x => x.ServiceRequest).FirstOrDefaultAsync(x => x.Id == bookingId, ct) ?? throw new NotFoundException("Booking", bookingId);
        if (!BookingService.IsParty(b, _user)) throw new ForbiddenException();
        var settings = await _settings.GetAsync(ct);
        var last = await _db.LocationLogs.AsNoTracking().Where(l => l.BookingId == bookingId).OrderByDescending(l => l.RecordedAt).FirstOrDefaultAsync(ct);
        LocationUpdateDto? lastDto = last is null ? null : new LocationUpdateDto(bookingId, (double)last.Latitude, (double)last.Longitude, (double?)last.AccuracyMeters, last.RecordedAt);

        double? destLat = (double?)b.ServiceRequest.Latitude, destLng = (double?)b.ServiceRequest.Longitude;
        double? distance = null, eta = null;
        if (lastDto is not null && destLat is not null && destLng is not null)
        {
            distance = Math.Round(GeoMath.HaversineKm(lastDto.Latitude, lastDto.Longitude, destLat.Value, destLng.Value), 2);
            eta = GeoMath.EtaMinutes(distance.Value, settings.EtaAverageSpeedKmh);
        }
        return new TrackingSnapshotDto(bookingId, b.Status, b.TrackingActive, b.TrackingConsentAt, b.TrackingActive ? lastDto : null, destLat, destLng, distance, eta, settings.EtaAverageSpeedKmh);
    }

    /// <summary>Admin support context: recent location history for a booking (e.g. when investigating a complaint).</summary>
    public async Task<AdminBookingLocationDto> GetAdminHistoryAsync(int bookingId, CancellationToken ct = default)
    {
        if (_user.Role != UserRole.Admin) throw new ForbiddenException();
        if (!await _db.Bookings.AnyAsync(b => b.Id == bookingId, ct)) throw new NotFoundException("Booking", bookingId);
        var logs = await _db.LocationLogs.AsNoTracking().Where(l => l.BookingId == bookingId).OrderByDescending(l => l.RecordedAt).Take(50)
            .Select(l => new LocationUpdateDto(l.BookingId, (double)l.Latitude, (double)l.Longitude, (double?)l.AccuracyMeters, l.RecordedAt)).ToListAsync(ct);
        return new AdminBookingLocationDto(bookingId, logs.FirstOrDefault(), logs);
    }
}
