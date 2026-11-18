using Microsoft.EntityFrameworkCore;
using SmartFix.Application.Common.Interfaces;
using SmartFix.Application.DTOs;
using SmartFix.Domain.Entities;
using SmartFix.Domain.Enums;
using SmartFix.Domain.Exceptions;

namespace SmartFix.Application.Services;

public class FavoriteService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUser _user;

    public FavoriteService(IAppDbContext db, ICurrentUser user)
    {
        _db = db;
        _user = user;
    }

    public async Task<IReadOnlyList<FavoriteDto>> ListAsync(CancellationToken ct = default)
    {
        var favs = await _db.Favorites.AsNoTracking()
            .Include(f => f.Technician).ThenInclude(t => t.Skills).ThenInclude(s => s.ServiceCategory)
            .Where(f => f.CustomerId == _user.Id && f.Technician.DeletedAt == null)
            .OrderByDescending(f => f.CreatedAt).ToListAsync(ct);
        return favs.Select(f => new FavoriteDto(f.TechnicianId, f.Technician.Nickname,
            f.Technician.ProfilePhotoPath is null ? null : FileUrls.TechnicianPhoto(f.TechnicianId), f.Technician.AverageRating, f.Technician.RatingCount,
            f.Technician.Skills.Select(s => s.ServiceCategory.NameAr).ToList(), f.Technician.Skills.Select(s => s.ServiceCategory.NameEn).ToList(), f.CreatedAt)).ToList();
    }

    public async Task AddAsync(int technicianId, CancellationToken ct = default)
    {
        var exists = await TechnicianSuggestionService.EligibleTechnicians(_db.Technicians).AnyAsync(t => t.Id == technicianId, ct);
        if (!exists) throw new NotFoundException("Technician", technicianId);
        if (await _db.Favorites.AnyAsync(f => f.CustomerId == _user.Id && f.TechnicianId == technicianId, ct)) return;
        _db.Favorites.Add(new Favorite { CustomerId = _user.Id, TechnicianId = technicianId });
        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { /* unique index raced with a concurrent add: already a favorite */ }
    }

    public async Task RemoveAsync(int technicianId, CancellationToken ct = default)
    {
        var f = await _db.Favorites.FirstOrDefaultAsync(x => x.CustomerId == _user.Id && x.TechnicianId == technicianId, ct);
        if (f is null) return;
        _db.Favorites.Remove(f);
        await _db.SaveChangesAsync(ct);
    }
}
