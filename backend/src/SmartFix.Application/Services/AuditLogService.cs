using Microsoft.EntityFrameworkCore;
using SmartFix.Application.Common.Interfaces;
using SmartFix.Application.Common.Models;
using SmartFix.Application.DTOs;

namespace SmartFix.Application.Services;

public class AuditLogService
{
    private readonly IAppDbContext _db;
    public AuditLogService(IAppDbContext db) => _db = db;

    public async Task<PagedResult<AuditLogDto>> ListAsync(string? action, string? entityType, int? adminId, DateTime? from, DateTime? to, int page, int pageSize, CancellationToken ct = default)
    {
        var q = _db.AuditLogs.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(action)) q = q.Where(a => a.Action.StartsWith(action));
        if (!string.IsNullOrWhiteSpace(entityType)) q = q.Where(a => a.EntityType == entityType);
        if (adminId is not null) q = q.Where(a => a.AdminId == adminId);
        if (from is not null) q = q.Where(a => a.CreatedAt >= from);
        if (to is not null) q = q.Where(a => a.CreatedAt <= to);
        return await q.OrderByDescending(a => a.CreatedAt)
            .Select(a => new AuditLogDto(a.Id, a.AdminId, a.AdminEmail, a.Action, a.EntityType, a.EntityId, a.MetadataJson, a.CreatedAt))
            .ToPagedResultAsync(page, pageSize, ct);
    }
}
