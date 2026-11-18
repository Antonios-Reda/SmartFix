using Microsoft.EntityFrameworkCore;
using SmartFix.Application.Common.Interfaces;
using SmartFix.Application.Common.Models;
using SmartFix.Application.DTOs;
using SmartFix.Domain.Entities;
using SmartFix.Domain.Enums;
using SmartFix.Domain.Exceptions;

namespace SmartFix.Application.Services;

public class CatalogService
{
    private readonly IAppDbContext _db;
    private readonly IAuditLogger _audit;

    public CatalogService(IAppDbContext db, IAuditLogger audit)
    {
        _db = db;
        _audit = audit;
    }

    // ---------------- locations
    public async Task<IReadOnlyList<GovernorateDto>> GetGovernoratesAsync(CancellationToken ct = default) =>
        await _db.Governorates.AsNoTracking().OrderBy(g => g.Id).Select(g => new GovernorateDto(g.Id, g.Code, g.NameAr, g.NameEn)).ToListAsync(ct);

    public async Task<IReadOnlyList<AreaDto>> GetAreasAsync(int governorateId, CancellationToken ct = default) =>
        await _db.Areas.AsNoTracking().Where(a => a.GovernorateId == governorateId).OrderBy(a => a.NameEn)
            .Select(a => new AreaDto(a.Id, a.GovernorateId, a.NameAr, a.NameEn)).ToListAsync(ct);

    // ---------------- catalog (public)
    public async Task<IReadOnlyList<ServiceCategoryDto>> GetCategoriesAsync(bool includeInactive, CancellationToken ct = default)
    {
        var q = _db.ServiceCategories.AsNoTracking();
        if (!includeInactive) q = q.Where(c => c.IsActive);
        return await q.OrderBy(c => c.SortOrder).ThenBy(c => c.Id)
            .Select(c => new ServiceCategoryDto(c.Id, c.Slug, c.NameAr, c.NameEn, c.DescriptionAr, c.DescriptionEn, c.IconKey, c.SortOrder, c.IsActive,
                c.Services.Count(s => includeInactive || s.IsActive)))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<CategoryWithServicesDto>> GetCatalogAsync(bool includeInactive, CancellationToken ct = default)
    {
        var categories = await GetCategoriesAsync(includeInactive, ct);
        var q = _db.Services.AsNoTracking().Include(s => s.Category).AsQueryable();
        if (!includeInactive) q = q.Where(s => s.IsActive && s.Category.IsActive);
        var services = await q.OrderBy(s => s.NameEn).ToListAsync(ct);
        return categories.Select(c => new CategoryWithServicesDto(c, services.Where(s => s.CategoryId == c.Id).Select(s => s.ToDto()).ToList())).ToList();
    }

    /// <summary>Active service entity (used by the public price-quote endpoint).</summary>
    public async Task<Service> GetServiceEntityAsync(int id, CancellationToken ct = default)
    {
        var s = await _db.Services.AsNoTracking().Include(x => x.Category).FirstOrDefaultAsync(x => x.Id == id, ct)
                ?? throw new NotFoundException("Service", id);
        if (!s.IsActive || !s.Category.IsActive) throw new BusinessRuleException(ErrorCodes.ServiceInactive, "This service is no longer available.");
        return s;
    }

    /// <summary>Public lookup: soft-deleted (inactive) services and services of inactive categories are not exposed.</summary>
    public async Task<ServiceDto> GetServiceAsync(int id, CancellationToken ct = default)
    {
        var s = await _db.Services.AsNoTracking().Include(x => x.Category).FirstOrDefaultAsync(x => x.Id == id, ct);
        if (s is null || !s.IsActive || !s.Category.IsActive) throw new NotFoundException("Service", id);
        return s.ToDto();
    }

    // ---------------- admin CRUD: categories
    public async Task<ServiceCategoryDto> CreateCategoryAsync(UpsertCategoryRequest r, CancellationToken ct = default)
    {
        var slug = NormalizeSlug(r.Slug);
        if (await _db.ServiceCategories.AnyAsync(c => c.Slug == slug, ct))
            throw new ConflictException(ErrorCodes.Conflict, "A category with this slug already exists.");
        var c = new ServiceCategory
        {
            Slug = slug, NameAr = r.NameAr.Trim(), NameEn = r.NameEn.Trim(), DescriptionAr = r.DescriptionAr?.Trim(),
            DescriptionEn = r.DescriptionEn?.Trim(), IconKey = r.IconKey.Trim(), SortOrder = r.SortOrder, IsActive = r.IsActive
        };
        _db.ServiceCategories.Add(c);
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("catalog.category.created", "ServiceCategory", c.Id, new { c.Slug, c.NameEn }, ct);
        return c.ToDto();
    }

    public async Task<ServiceCategoryDto> UpdateCategoryAsync(int id, UpsertCategoryRequest r, CancellationToken ct = default)
    {
        var c = await _db.ServiceCategories.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("ServiceCategory", id);
        var slug = NormalizeSlug(r.Slug);
        if (await _db.ServiceCategories.AnyAsync(x => x.Slug == slug && x.Id != id, ct))
            throw new ConflictException(ErrorCodes.Conflict, "A category with this slug already exists.");
        c.Slug = slug; c.NameAr = r.NameAr.Trim(); c.NameEn = r.NameEn.Trim(); c.DescriptionAr = r.DescriptionAr?.Trim();
        c.DescriptionEn = r.DescriptionEn?.Trim(); c.IconKey = r.IconKey.Trim(); c.SortOrder = r.SortOrder; c.IsActive = r.IsActive;
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("catalog.category.updated", "ServiceCategory", c.Id, new { c.Slug, c.NameEn, c.IsActive }, ct);
        var count = await _db.Services.CountAsync(s => s.CategoryId == id, ct);
        return c.ToDto(count);
    }

    /// <summary>Categories are never physically deleted (service requests reference them); they are deactivated.</summary>
    public async Task DeactivateCategoryAsync(int id, CancellationToken ct = default)
    {
        var c = await _db.ServiceCategories.Include(x => x.Services).FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("ServiceCategory", id);
        c.IsActive = false;
        foreach (var s in c.Services) { s.IsActive = false; s.UpdatedAt = DateTime.UtcNow; }
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("catalog.category.deactivated", "ServiceCategory", c.Id, new { c.Slug }, ct);
    }

    // ---------------- admin CRUD: services
    public async Task<ServiceDto> CreateServiceAsync(UpsertServiceRequest r, CancellationToken ct = default)
    {
        ValidateService(r);
        var category = await _db.ServiceCategories.FirstOrDefaultAsync(c => c.Id == r.CategoryId, ct) ?? throw new NotFoundException("ServiceCategory", r.CategoryId);
        var s = new Service
        {
            CategoryId = r.CategoryId, NameAr = r.NameAr.Trim(), NameEn = r.NameEn.Trim(), DescriptionAr = r.DescriptionAr?.Trim(),
            DescriptionEn = r.DescriptionEn?.Trim(), PricingUnit = r.PricingUnit, BasePrice = Math.Round(r.BasePrice, 2, MidpointRounding.AwayFromZero),
            Currency = string.IsNullOrWhiteSpace(r.Currency) ? "EGP" : r.Currency.Trim().ToUpperInvariant(), IsActive = r.IsActive, Category = category
        };
        _db.Services.Add(s);
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("catalog.service.created", "Service", s.Id, new { s.NameEn, s.PricingUnit, s.BasePrice, s.Currency }, ct);
        return s.ToDto();
    }

    public async Task<ServiceDto> UpdateServiceAsync(int id, UpsertServiceRequest r, CancellationToken ct = default)
    {
        ValidateService(r);
        var s = await _db.Services.Include(x => x.Category).FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Service", id);
        if (s.CategoryId != r.CategoryId)
        {
            s.Category = await _db.ServiceCategories.FirstOrDefaultAsync(c => c.Id == r.CategoryId, ct) ?? throw new NotFoundException("ServiceCategory", r.CategoryId);
            s.CategoryId = r.CategoryId;
        }
        s.NameAr = r.NameAr.Trim(); s.NameEn = r.NameEn.Trim(); s.DescriptionAr = r.DescriptionAr?.Trim(); s.DescriptionEn = r.DescriptionEn?.Trim();
        s.PricingUnit = r.PricingUnit; s.BasePrice = Math.Round(r.BasePrice, 2, MidpointRounding.AwayFromZero);
        s.Currency = string.IsNullOrWhiteSpace(r.Currency) ? "EGP" : r.Currency.Trim().ToUpperInvariant(); s.IsActive = r.IsActive; s.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        // Existing bookings keep their own price snapshot; catalog changes never affect them.
        await _audit.LogAsync("catalog.service.updated", "Service", s.Id, new { s.NameEn, s.PricingUnit, s.BasePrice, s.Currency, s.IsActive }, ct);
        return s.ToDto();
    }

    public async Task DeactivateServiceAsync(int id, CancellationToken ct = default)
    {
        var s = await _db.Services.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Service", id);
        s.IsActive = false;
        s.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("catalog.service.deactivated", "Service", s.Id, new { s.NameEn }, ct);
    }

    private static void ValidateService(UpsertServiceRequest r)
    {
        if (r.BasePrice <= 0) throw new BusinessRuleException(ErrorCodes.InvalidPrice, "Base price must be greater than zero.");
        if (r.BasePrice > 1_000_000) throw new BusinessRuleException(ErrorCodes.InvalidPrice, "Base price is too large.");
        if (!Enum.IsDefined(r.PricingUnit)) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "Invalid pricing unit.");
    }

    private static string NormalizeSlug(string slug)
    {
        var s = new string((slug ?? string.Empty).Trim().ToLowerInvariant().Select(ch => char.IsLetterOrDigit(ch) ? ch : '-').ToArray()).Trim('-');
        if (s.Length < 2) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "Slug must contain at least 2 characters.");
        return s;
    }
}
