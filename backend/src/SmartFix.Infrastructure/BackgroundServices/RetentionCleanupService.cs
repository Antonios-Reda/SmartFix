using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SmartFix.Application.Common.Options;
using SmartFix.Infrastructure.Persistence;

namespace SmartFix.Infrastructure.BackgroundServices;

/// <summary>
/// Periodic data-minimisation job: deletes GPS location logs older than Retention:LocationLogDays (default 7),
/// chatbot sessions idle for more than Retention:ChatDays (default 30) and expired idempotency records.
/// </summary>
public class RetentionCleanupService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly RetentionOptions _options;
    private readonly ILogger<RetentionCleanupService> _logger;

    public RetentionCleanupService(IServiceScopeFactory scopeFactory, IOptions<RetentionOptions> options, ILogger<RetentionCleanupService> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Small initial delay so the cleanup never competes with startup migrations/seeding.
        try { await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken); } catch (OperationCanceledException) { return; }

        var interval = TimeSpan.FromMinutes(Math.Max(1, _options.CleanupIntervalMinutes));
        using var timer = new PeriodicTimer(interval);
        do
        {
            try { await RunOnceAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            catch (Exception ex) { _logger.LogError(ex, "Retention cleanup failed"); }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    public async Task RunOnceAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTime.UtcNow;

        var locationCutoff = now.AddDays(-Math.Max(1, _options.LocationLogDays));
        var locations = await db.LocationLogs.Where(l => l.RecordedAt < locationCutoff).ExecuteDeleteAsync(ct);

        var chatCutoff = now.AddDays(-Math.Max(1, _options.ChatDays));
        var staleSessions = await db.ChatSessions.Where(s => s.LastActivityAt < chatCutoff).Select(s => s.Id).ToListAsync(ct);
        var chats = 0;
        if (staleSessions.Count > 0)
        {
            await db.ChatMessages.Where(m => staleSessions.Contains(m.SessionId)).ExecuteDeleteAsync(ct);
            chats = await db.ChatSessions.Where(s => staleSessions.Contains(s.Id)).ExecuteDeleteAsync(ct);
        }

        var idempotency = await db.IdempotencyKeys.Where(i => i.ExpiresAt < now).ExecuteDeleteAsync(ct);

        if (locations + chats + idempotency > 0)
            _logger.LogInformation("Retention cleanup removed {Locations} location logs, {Chats} chat sessions, {Idempotency} idempotency records", locations, chats, idempotency);
    }
}
