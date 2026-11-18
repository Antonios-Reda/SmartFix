using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SmartFix.Application.Common.Interfaces;
using SmartFix.Application.Common.Models;
using SmartFix.Application.Services;
using SmartFix.Domain.Entities;
using SmartFix.Domain.Enums;
using SmartFix.Domain.Exceptions;

namespace SmartFix.Infrastructure.Services;

public class SystemClock : IClock
{
    public DateTime UtcNow => DateTime.UtcNow;
}

public class HostEnvironmentInfo : IHostEnvironmentInfo
{
    private readonly IHostEnvironment _env;
    public HostEnvironmentInfo(IHostEnvironment env) => _env = env;
    public bool IsDevelopment => _env.IsDevelopment();
}

/// <summary>
/// Persists administrator actions to AUDIT_LOGS. Metadata is serialized to JSON after removing keys that could carry
/// secrets or national identifiers; this is the single choke point for what ends up in the audit trail.
/// </summary>
public class AuditLogger : IAuditLogger
{
    private static readonly string[] ForbiddenKeyFragments = { "password", "secret", "token", "nationalid", "national_id", "hash", "apikey", "authorization", "cookie" };
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull };
    private readonly IAppDbContext _db;
    private readonly ICurrentUser _user;

    public AuditLogger(IAppDbContext db, ICurrentUser user)
    {
        _db = db;
        _user = user;
    }

    public Task LogAsync(string action, string entityType, object? entityId, object? metadata = null, CancellationToken ct = default)
    {
        string? json = null;
        if (metadata is not null)
        {
            var element = JsonSerializer.SerializeToElement(metadata, JsonOpts);
            json = JsonSerializer.Serialize(Sanitize(element), JsonOpts);
        }
        _db.AuditLogs.Add(new AuditLog
        {
            AdminId = _user.IsAuthenticated && _user.Role == UserRole.Admin ? _user.Id : 0,
            AdminEmail = _user.Role == UserRole.Admin && _user.Email is not null ? EmailNormalizer.Mask(_user.Email) : "system",
            Action = action,
            EntityType = entityType,
            EntityId = entityId?.ToString(),
            MetadataJson = json,
            IpAddress = _user.IpAddress,
            CorrelationId = _user.CorrelationId
        });
        // Saved together with the business change by the calling service's SaveChanges (same transaction).
        return Task.CompletedTask;
    }

    private static object? Sanitize(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                var dict = new Dictionary<string, object?>();
                foreach (var prop in element.EnumerateObject())
                {
                    var lower = prop.Name.ToLowerInvariant().Replace("_", "");
                    if (ForbiddenKeyFragments.Any(f => lower.Contains(f.Replace("_", "")))) { dict[prop.Name] = "[redacted]"; continue; }
                    dict[prop.Name] = Sanitize(prop.Value);
                }
                return dict;
            case JsonValueKind.Array:
                return element.EnumerateArray().Select(Sanitize).ToList();
            case JsonValueKind.String:
                var s = element.GetString();
                return s is { Length: > 500 } ? s[..500] + "…" : s;
            case JsonValueKind.Number:
                return element.TryGetInt64(out var l) ? l : element.GetDecimal();
            case JsonValueKind.True: return true;
            case JsonValueKind.False: return false;
            default: return null;
        }
    }
}

/// <summary>
/// Looks up the account on every authenticated request so that blocked or soft-deleted accounts are rejected
/// immediately even while they still hold a valid access token. Results are cached for a few seconds only.
/// </summary>
public class AccountStatusChecker : IAccountStatusChecker
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(5);
    private readonly IAppDbContext _db;
    private readonly IMemoryCache _cache;

    public AccountStatusChecker(IAppDbContext db, IMemoryCache cache)
    {
        _db = db;
        _cache = cache;
    }

    public async Task<string?> GetRejectionCodeAsync(UserRole role, int accountId, CancellationToken ct = default)
    {
        var key = $"acct-status:{role}:{accountId}";
        if (_cache.TryGetValue(key, out string? cached)) return cached == string.Empty ? null : cached;

        string? code = role switch
        {
            UserRole.Customer => Evaluate(await _db.Customers.IgnoreQueryFilters().Where(c => c.Id == accountId).Select(c => new StatusRow(c.Status, c.DeletedAt)).FirstOrDefaultAsync(ct)),
            UserRole.Technician => Evaluate(await _db.Technicians.IgnoreQueryFilters().Where(c => c.Id == accountId).Select(c => new StatusRow(c.Status, c.DeletedAt)).FirstOrDefaultAsync(ct)),
            UserRole.Admin => Evaluate(await _db.Admins.IgnoreQueryFilters().Where(c => c.Id == accountId).Select(c => new StatusRow(c.Status, null)).FirstOrDefaultAsync(ct)),
            _ => ErrorCodes.Unauthorized
        };
        _cache.Set(key, code ?? string.Empty, CacheTtl);
        return code;
    }

    public void Invalidate(UserRole role, int accountId) => _cache.Remove($"acct-status:{role}:{accountId}");

    private static string? Evaluate(StatusRow? row)
    {
        if (row is null || row.DeletedAt is not null) return ErrorCodes.AccountDeleted;
        if (row.Status == AccountStatus.Blocked) return ErrorCodes.AccountBlocked;
        return null;
    }

    private sealed record StatusRow(AccountStatus Status, DateTime? DeletedAt);
}

/// <summary>
/// Default IEmailSender: logs a masked notification instead of sending. Replace with an SMTP/SendGrid implementation
/// in production (register it in Infrastructure DependencyInjection).
/// </summary>
public class LoggingEmailSender : IEmailSender
{
    private readonly ILogger<LoggingEmailSender> _logger;
    public LoggingEmailSender(ILogger<LoggingEmailSender> logger) => _logger = logger;

    public Task SendPasswordResetAsync(string toEmail, string resetUrl, string language, CancellationToken ct = default)
    {
        // The reset URL itself is never logged: it contains the single-use token.
        _logger.LogInformation("Password reset email requested for {Email} (language {Language}). No SMTP provider is configured; the message was not sent.", EmailNormalizer.Mask(toEmail), language);
        return Task.CompletedTask;
    }
}
