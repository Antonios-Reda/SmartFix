using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SmartFix.Application.Common.Interfaces;
using SmartFix.Application.Common.Models;
using SmartFix.Application.DTOs;
using SmartFix.Domain.Entities;
using SmartFix.Domain.Enums;
using SmartFix.Domain.Exceptions;

namespace SmartFix.Application.Services;

public class NotificationService
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);
    private readonly IAppDbContext _db;
    private readonly IRealtimeNotifier _realtime;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(IAppDbContext db, IRealtimeNotifier realtime, ICurrentUser currentUser, ILogger<NotificationService> logger)
    {
        _db = db;
        _realtime = realtime;
        _currentUser = currentUser;
        _logger = logger;
    }

    /// <summary>Persists a notification and pushes it over SignalR. Never throws to callers (best effort delivery).</summary>
    public async Task NotifyAsync(UserRole role, int recipientId, NotificationType type, string? referenceType, int? referenceId, object? data = null, CancellationToken ct = default)
    {
        var n = new Notification
        {
            RecipientRole = role, RecipientId = recipientId, Type = type, ReferenceType = referenceType, ReferenceId = referenceId,
            DataJson = data is null ? null : JsonSerializer.Serialize(data, JsonOpts)
        };
        _db.Notifications.Add(n);
        await _db.SaveChangesAsync(ct);
        try
        {
            await _realtime.NotifyUserAsync(role, recipientId, "NotificationReceived", n.ToDto(), ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Realtime notification delivery failed for {Role} {Id}", role, recipientId);
        }
    }

    public async Task NotifyAdminsAsync(NotificationType type, string? referenceType, int? referenceId, object? data = null, CancellationToken ct = default)
    {
        var admins = await _db.Admins.Where(a => a.Status == AccountStatus.Active).Select(a => a.Id).ToListAsync(ct);
        foreach (var id in admins) await NotifyAsync(UserRole.Admin, id, type, referenceType, referenceId, data, ct);
    }

    public async Task<PagedResult<NotificationDto>> ListAsync(bool unreadOnly, int page, int pageSize, CancellationToken ct = default)
    {
        var q = _db.Notifications.AsNoTracking().Where(n => n.RecipientRole == _currentUser.Role && n.RecipientId == _currentUser.Id);
        if (unreadOnly) q = q.Where(n => !n.IsRead);
        return await q.OrderByDescending(n => n.CreatedAt).Select(n => new NotificationDto(n.Id, n.Type, n.ReferenceType, n.ReferenceId, n.DataJson, n.IsRead, n.CreatedAt))
            .ToPagedResultAsync(page, pageSize, ct);
    }

    public Task<int> UnreadCountAsync(CancellationToken ct = default) =>
        _db.Notifications.CountAsync(n => n.RecipientRole == _currentUser.Role && n.RecipientId == _currentUser.Id && !n.IsRead, ct);

    public async Task MarkReadAsync(int id, CancellationToken ct = default)
    {
        var n = await _db.Notifications.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Notification", id);
        if (n.RecipientRole != _currentUser.Role || n.RecipientId != _currentUser.Id) throw new ForbiddenException();
        if (!n.IsRead) { n.IsRead = true; n.ReadAt = DateTime.UtcNow; await _db.SaveChangesAsync(ct); }
    }

    public async Task MarkAllReadAsync(CancellationToken ct = default)
    {
        var list = await _db.Notifications.Where(n => n.RecipientRole == _currentUser.Role && n.RecipientId == _currentUser.Id && !n.IsRead).ToListAsync(ct);
        foreach (var n in list) { n.IsRead = true; n.ReadAt = DateTime.UtcNow; }
        await _db.SaveChangesAsync(ct);
    }
}
