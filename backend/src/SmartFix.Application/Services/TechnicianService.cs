using Microsoft.EntityFrameworkCore;
using SmartFix.Application.Common.Interfaces;
using SmartFix.Application.DTOs;
using SmartFix.Domain.Entities;
using SmartFix.Domain.Enums;
using SmartFix.Domain.Exceptions;
using SmartFix.Domain.Services;

namespace SmartFix.Application.Services;

public class TechnicianService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUser _user;
    private readonly IUploadProcessor _uploads;
    private readonly IFileStorage _storage;
    private readonly BookingService _bookings;
    private readonly PayoutService _payouts;
    private readonly CommissionSettlementService _commission;
    private readonly IPlatformSettingsProvider _settings;

    public TechnicianService(IAppDbContext db, ICurrentUser user, IUploadProcessor uploads, IFileStorage storage, BookingService bookings,
        PayoutService payouts, CommissionSettlementService commission, IPlatformSettingsProvider settings)
    {
        _db = db;
        _user = user;
        _uploads = uploads;
        _storage = storage;
        _bookings = bookings;
        _payouts = payouts;
        _commission = commission;
        _settings = settings;
    }

    public async Task<TechnicianProfileDto> GetProfileAsync(int? technicianId = null, CancellationToken ct = default)
    {
        var id = technicianId ?? _user.Id;
        if (technicianId is not null && technicianId != _user.Id && _user.Role != UserRole.Admin) throw new ForbiddenException();
        var t = await _db.Technicians.AsNoTracking()
            .Include(x => x.Skills).ThenInclude(s => s.ServiceCategory)
            .Include(x => x.Areas).ThenInclude(a => a.Area)
            .Include(x => x.AvailabilitySlots).Include(x => x.VerificationDocs)
            .FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Technician", id);
        return ToProfile(t);
    }

    public static TechnicianProfileDto ToProfile(Technician t) => new(t.Id, t.FullName, t.Nickname, t.Email, t.Phone, t.PreferredLanguage, t.Bio, t.YearsOfExperience,
        t.ProfilePhotoPath is null ? null : FileUrls.TechnicianPhoto(t.Id), t.VerificationStatus, t.VerificationNote, t.Status, t.IsAvailable, t.AverageRating, t.RatingCount,
        t.Skills.Select(s => s.ServiceCategory.ToDto()).ToList(), t.Areas.Select(a => a.Area.ToDto()).ToList(),
        t.AvailabilitySlots.OrderBy(s => s.DayOfWeek).ThenBy(s => s.StartTime).Select(s => s.ToDto()).ToList(),
        t.VerificationDocs.OrderBy(d => d.DocType).ThenBy(d => d.CreatedAt).Select(d => new VerificationDocDto(d.Id, d.DocType, FileUrls.VerificationDoc(d.Id), d.OriginalFileName, d.CreatedAt)).ToList(),
        t.CreatedAt);

    public async Task<TechnicianProfileDto> UpdateProfileAsync(UpdateTechnicianProfileRequest r, CancellationToken ct = default)
    {
        var t = await Me(ct);
        t.FullName = r.FullName.Trim();
        t.Nickname = r.Nickname.Trim();
        t.Phone = r.Phone?.Trim();
        t.PreferredLanguage = AuthService.NormalizeLanguage(r.PreferredLanguage);
        t.Bio = r.Bio?.Trim();
        t.YearsOfExperience = Math.Clamp(r.YearsOfExperience, 0, 60);
        t.IsAvailable = r.IsAvailable;
        t.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return await GetProfileAsync(null, ct);
    }

    public async Task<TechnicianProfileDto> UpdateSkillsAsync(int[] categoryIds, CancellationToken ct = default)
    {
        var ids = categoryIds.Distinct().ToArray();
        if (ids.Length == 0) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "Select at least one skill.");
        var valid = await _db.ServiceCategories.Where(c => ids.Contains(c.Id) && c.IsActive).Select(c => c.Id).ToListAsync(ct);
        if (valid.Count != ids.Length) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "One or more categories are invalid.");
        var t = await _db.Technicians.Include(x => x.Skills).FirstAsync(x => x.Id == _user.Id, ct);
        foreach (var s in t.Skills.Where(s => !ids.Contains(s.ServiceCategoryId)).ToList()) _db.TechnicianSkills.Remove(s);
        foreach (var id in ids.Where(id => t.Skills.All(s => s.ServiceCategoryId != id))) t.Skills.Add(new TechnicianSkill { ServiceCategoryId = id });
        t.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return await GetProfileAsync(null, ct);
    }

    public async Task<TechnicianProfileDto> UpdateAreasAsync(int[] areaIds, CancellationToken ct = default)
    {
        var ids = areaIds.Distinct().ToArray();
        if (ids.Length == 0) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "Select at least one service area.");
        if (ids.Length > 50) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "Too many service areas.");
        var valid = await _db.Areas.Where(a => ids.Contains(a.Id)).Select(a => a.Id).ToListAsync(ct);
        if (valid.Count != ids.Length) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "One or more areas are invalid.");
        var t = await _db.Technicians.Include(x => x.Areas).FirstAsync(x => x.Id == _user.Id, ct);
        foreach (var a in t.Areas.Where(a => !ids.Contains(a.AreaId)).ToList()) _db.TechnicianAreas.Remove(a);
        foreach (var id in ids.Where(id => t.Areas.All(a => a.AreaId != id))) t.Areas.Add(new TechnicianArea { AreaId = id });
        t.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return await GetProfileAsync(null, ct);
    }

    public async Task<TechnicianProfileDto> UpdateAvailabilityAsync(IReadOnlyList<AvailabilitySlotDto> slots, CancellationToken ct = default)
    {
        if (slots.Count > 21) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "Too many availability slots.");
        var parsed = new List<AvailabilitySlot>();
        foreach (var s in slots)
        {
            if (s.DayOfWeek is < 0 or > 6) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "Invalid day of week.");
            if (!TimeSpan.TryParse(s.StartTime, out var start) || !TimeSpan.TryParse(s.EndTime, out var end) || start >= end || end > TimeSpan.FromHours(24))
                throw new BusinessRuleException(ErrorCodes.ValidationFailed, "Invalid time range.");
            parsed.Add(new AvailabilitySlot { TechnicianId = _user.Id, DayOfWeek = s.DayOfWeek, StartTime = start, EndTime = end });
        }
        var t = await _db.Technicians.Include(x => x.AvailabilitySlots).FirstAsync(x => x.Id == _user.Id, ct);
        foreach (var old in t.AvailabilitySlots.ToList()) _db.AvailabilitySlots.Remove(old);
        foreach (var p in parsed) t.AvailabilitySlots.Add(p);
        t.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return await GetProfileAsync(null, ct);
    }

    public async Task<TechnicianProfileDto> UploadPhotoAsync(UploadedFile file, CancellationToken ct = default)
    {
        var t = await Me(ct);
        var stored = await _uploads.ProcessImageAsync(file.Content, file.FileName, file.Length, "technician-photos", ct);
        var old = t.ProfilePhotoPath;
        t.ProfilePhotoPath = stored.StoragePath;
        t.ProfilePhotoContentType = stored.ContentType;
        t.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        if (old is not null) await _storage.DeleteAsync(old, ct);
        return await GetProfileAsync(null, ct);
    }

    public async Task<TechnicianProfileDto> UploadVerificationDocsAsync(IReadOnlyList<(VerificationDocType Type, UploadedFile File)> files, CancellationToken ct = default)
    {
        if (files.Count == 0) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "No documents were provided.");
        if (files.Count > 8) throw new BusinessRuleException(ErrorCodes.TooManyFiles, "Too many files.");
        var t = await _db.Technicians.Include(x => x.VerificationDocs).FirstAsync(x => x.Id == _user.Id, ct);
        if (t.VerificationStatus == VerificationStatus.Verified) throw new BusinessRuleException(ErrorCodes.InvalidStateTransition, "Your account is already verified.");

        foreach (var (type, file) in files)
        {
            var stored = type == VerificationDocType.CERTIFICATE
                ? await _uploads.ProcessDocumentAsync(file.Content, file.FileName, file.Length, "verification-docs", ct)
                : await _uploads.ProcessImageAsync(file.Content, file.FileName, file.Length, "verification-docs", ct);

            if (type != VerificationDocType.CERTIFICATE)
            {
                // Only one of each identity document is kept; replace previous uploads.
                foreach (var old in t.VerificationDocs.Where(d => d.DocType == type).ToList())
                {
                    _db.TechnicianVerificationDocs.Remove(old);
                    await _storage.DeleteAsync(old.StoragePath, ct);
                }
            }
            var doc = new TechnicianVerificationDoc { DocType = type, StoragePath = stored.StoragePath, ContentType = stored.ContentType, SizeBytes = stored.SizeBytes, OriginalFileName = stored.SafeFileName };
            t.VerificationDocs.Add(doc);
            if (type == VerificationDocType.PROFILE_PHOTO)
            {
                t.ProfilePhotoPath = stored.StoragePath;
                t.ProfilePhotoContentType = stored.ContentType;
            }
        }
        // A rejected technician who re-uploads documents goes back into the review queue.
        if (t.VerificationStatus == VerificationStatus.Rejected) { t.VerificationStatus = VerificationStatus.PendingVerification; t.VerificationNote = null; }
        t.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return await GetProfileAsync(null, ct);
    }

    public async Task<TechnicianDashboardDto> GetDashboardAsync(CancellationToken ct = default)
    {
        var t = await _db.Technicians.AsNoTracking().Include(x => x.Skills).Include(x => x.Areas).Include(x => x.AvailabilitySlots).Include(x => x.VerificationDocs).FirstAsync(x => x.Id == _user.Id, ct);
        var settings = await _settings.GetAsync(ct);
        var pending = await _db.Bookings.CountAsync(b => b.TechnicianId == t.Id && b.Status == BookingStatus.REQUESTED, ct);
        var active = await _bookings.CountActiveAsync(t.Id, ct);
        var completed = await _db.Bookings.CountAsync(b => b.TechnicianId == t.Id && (b.Status == BookingStatus.COMPLETED || b.Status == BookingStatus.CLOSED), ct);
        var payouts = await _payouts.SummaryForTechnicianAsync(t.Id, ct);
        // Outstanding commission from cash jobs; > 0 blocks new jobs (enforced server-side in BookingService/suggestions).
        var outstandingCommission = await _commission.OutstandingAsync(t.Id, ct);
        var recent = await _bookings.ListAsync(null, null, null, null, false, 1, 5, ct);
        var hasIdDocs = t.VerificationDocs.Any(d => d.DocType == VerificationDocType.NATIONAL_ID_FRONT) && t.VerificationDocs.Any(d => d.DocType == VerificationDocType.NATIONAL_ID_BACK) && t.VerificationDocs.Any(d => d.DocType == VerificationDocType.PROFILE_PHOTO);
        var profileComplete = hasIdDocs && t.Skills.Count > 0 && t.Areas.Count > 0 && t.AvailabilitySlots.Count > 0;
        return new TechnicianDashboardDto(t.VerificationStatus, t.VerificationNote, profileComplete, pending, active, completed, settings.MaxActiveBookingsPerTechnician,
            t.AverageRating, t.RatingCount, payouts, outstandingCommission, outstandingCommission > 0m, recent.Items);
    }

    private async Task<Technician> Me(CancellationToken ct) =>
        await _db.Technicians.FirstOrDefaultAsync(x => x.Id == _user.Id, ct) ?? throw new NotFoundException("Technician");
}
