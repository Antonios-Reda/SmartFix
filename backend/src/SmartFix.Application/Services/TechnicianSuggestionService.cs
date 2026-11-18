using Microsoft.EntityFrameworkCore;
using SmartFix.Application.Common.Interfaces;
using SmartFix.Application.Common.Models;
using SmartFix.Application.DTOs;
using SmartFix.Domain.Entities;
using SmartFix.Domain.Enums;
using SmartFix.Domain.Exceptions;
using SmartFix.Domain.Services;

namespace SmartFix.Application.Services;

/// <summary>Ranks eligible technicians for a service request. Only verified, active, non-blocked, non-deleted technicians qualify.</summary>
public class TechnicianSuggestionService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUser _user;
    private readonly IPlatformSettingsProvider _settings;

    public TechnicianSuggestionService(IAppDbContext db, ICurrentUser user, IPlatformSettingsProvider settings)
    {
        _db = db;
        _user = user;
        _settings = settings;
    }

    public static IQueryable<Technician> EligibleTechnicians(IQueryable<Technician> technicians) =>
        technicians.Where(t => t.VerificationStatus == VerificationStatus.Verified
                               && t.Status == AccountStatus.Active
                               && t.DeletedAt == null);

    /// <summary>Eligible technicians that may also RECEIVE new jobs: no outstanding platform commission.</summary>
    public static IQueryable<Technician> BookableTechnicians(IQueryable<Technician> technicians, IQueryable<CommissionDebt> debts) =>
        CommissionSettlementService.WithoutOutstandingDebt(EligibleTechnicians(technicians), debts);

    public async Task<IReadOnlyList<TechnicianSuggestionDto>> SuggestAsync(int requestId, CancellationToken ct = default)
    {
        var request = await _db.ServiceRequests.AsNoTracking().Include(r => r.Bookings).FirstOrDefaultAsync(r => r.Id == requestId, ct)
                      ?? throw new NotFoundException("ServiceRequest", requestId);
        if (request.CustomerId != _user.Id && _user.Role != UserRole.Admin) throw new ForbiddenException();

        var settings = await _settings.GetAsync(ct);
        var governorateAreaIds = await _db.Areas.Where(a => a.GovernorateId == request.GovernorateId).Select(a => a.Id).ToListAsync(ct);
        var excluded = request.Bookings.Where(b => b.Status is BookingStatus.DECLINED or BookingStatus.REQUESTED).Select(b => b.TechnicianId).ToHashSet();

        var candidates = await BookableTechnicians(_db.Technicians.AsNoTracking(), _db.CommissionDebts)
            .Where(t => t.IsAvailable
                        && t.Skills.Any(s => s.ServiceCategoryId == request.CategoryId)
                        && t.Areas.Any(a => governorateAreaIds.Contains(a.AreaId)))
            .Include(t => t.Skills).ThenInclude(s => s.ServiceCategory)
            .Include(t => t.Areas)
            .Include(t => t.AvailabilitySlots)
            .ToListAsync(ct);

        var ids = candidates.Select(c => c.Id).ToList();
        var activeCounts = await _db.Bookings.Where(b => ids.Contains(b.TechnicianId) && BookingStateMachine.ActiveStatuses.Contains(b.Status))
            .GroupBy(b => b.TechnicianId).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        var favorites = _user.Role == UserRole.Customer
            ? await _db.Favorites.Where(f => f.CustomerId == _user.Id && ids.Contains(f.TechnicianId)).Select(f => f.TechnicianId).ToListAsync(ct)
            : new List<int>();

        // Availability windows are entered in Cairo wall-clock time; the request date is stored in UTC.
        var preferredLocal = CairoTime.ToLocal(request.PreferredDate);
        var preferredDay = (int)preferredLocal.DayOfWeek;
        var preferredTime = preferredLocal.TimeOfDay;

        var results = new List<TechnicianSuggestionDto>();
        foreach (var t in candidates)
        {
            if (excluded.Contains(t.Id)) continue;
            var active = activeCounts.GetValueOrDefault(t.Id);
            if (active >= settings.MaxActiveBookingsPerTechnician) continue;

            var coversArea = t.Areas.Any(a => a.AreaId == request.AreaId);
            var availableNow = t.AvailabilitySlots.Any(s => s.DayOfWeek == preferredDay && s.StartTime <= preferredTime && s.EndTime >= preferredTime);
            var score = (coversArea ? 40 : 10) + (availableNow ? 25 : 0) + (int)Math.Round(t.AverageRating * 5)
                        + Math.Min(t.RatingCount, 10) + (settings.MaxActiveBookingsPerTechnician - active) * 3
                        + (favorites.Contains(t.Id) ? 5 : 0);

            results.Add(new TechnicianSuggestionDto(t.Id, t.Nickname, t.ProfilePhotoPath is null ? null : FileUrls.TechnicianPhoto(t.Id),
                t.AverageRating, t.RatingCount, t.YearsOfExperience, t.Bio,
                t.Skills.Select(s => s.ServiceCategory.NameAr).ToList(), t.Skills.Select(s => s.ServiceCategory.NameEn).ToList(),
                coversArea, availableNow, active, favorites.Contains(t.Id), score));
        }

        return results.OrderByDescending(r => r.MatchScore).ThenByDescending(r => r.AverageRating).Take(20).ToList();
    }

    public async Task<TechnicianPublicProfileDto> GetPublicProfileAsync(int technicianId, CancellationToken ct = default)
    {
        var t = await _db.Technicians.AsNoTracking()
            .Include(x => x.Skills).ThenInclude(s => s.ServiceCategory)
            .Include(x => x.Areas).ThenInclude(a => a.Area)
            .Include(x => x.AvailabilitySlots)
            .FirstOrDefaultAsync(x => x.Id == technicianId && x.DeletedAt == null, ct) ?? throw new NotFoundException("Technician", technicianId);

        if (_user.Role == UserRole.Customer && (t.VerificationStatus != VerificationStatus.Verified || t.Status != AccountStatus.Active))
            throw new NotFoundException("Technician", technicianId);

        // Full name is revealed to customers only when they share an accepted (or later) booking with the technician.
        var sharedBooking = _user.Role == UserRole.Customer
            ? await _db.Bookings.Where(b => b.TechnicianId == technicianId && b.CustomerId == _user.Id).Select(b => (BookingStatus?)b.Status).ToListAsync(ct)
            : new List<BookingStatus?>();
        var reveal = _user.Role != UserRole.Customer || sharedBooking.Any(s => s is not null && BookingStateMachine.RevealsTechnicianFullName(s.Value));

        var completed = await _db.Bookings.CountAsync(b => b.TechnicianId == technicianId && (b.Status == BookingStatus.COMPLETED || b.Status == BookingStatus.CLOSED), ct);
        var isFavorite = _user.Role == UserRole.Customer && await _db.Favorites.AnyAsync(f => f.CustomerId == _user.Id && f.TechnicianId == technicianId, ct);
        var reviews = await _db.Reviews.AsNoTracking().Include(r => r.Customer).Include(r => r.Booking)
            .Where(r => r.TechnicianId == technicianId).OrderByDescending(r => r.CreatedAt).Take(10).ToListAsync(ct);

        return new TechnicianPublicProfileDto(t.Id, reveal ? t.FullName : t.Nickname, reveal ? t.FullName : null,
            t.ProfilePhotoPath is null ? null : FileUrls.TechnicianPhoto(t.Id), t.Bio, t.YearsOfExperience, t.AverageRating, t.RatingCount, completed,
            t.Skills.Select(s => s.ServiceCategory.ToDto()).ToList(), t.Areas.Select(a => a.Area.ToDto()).ToList(),
            t.AvailabilitySlots.OrderBy(s => s.DayOfWeek).ThenBy(s => s.StartTime).Select(s => s.ToDto()).ToList(),
            t.IsAvailable, isFavorite, reviews.Select(r => r.ToDto()).ToList());
    }
}
