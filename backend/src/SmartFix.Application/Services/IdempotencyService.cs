using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SmartFix.Application.Common.Interfaces;
using SmartFix.Application.Common.Options;
using SmartFix.Domain.Entities;
using SmartFix.Domain.Exceptions;

namespace SmartFix.Application.Services;

public sealed record IdempotencyStart(IdempotencyRecord Record, bool IsReplay);

/// <summary>
/// Stores Idempotency-Key results per account. A unique index on (Role, AccountId, Key) guarantees that two concurrent
/// requests with the same key cannot both execute: the loser sees the winner's placeholder row.
/// </summary>
public class IdempotencyService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUser _user;
    private readonly RetentionOptions _retention;

    public IdempotencyService(IAppDbContext db, ICurrentUser user, IOptions<RetentionOptions> retention)
    {
        _db = db;
        _user = user;
        _retention = retention.Value;
    }

    public async Task<IdempotencyStart> BeginAsync(string key, string endpoint, string requestHash, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length > 128)
            throw new DomainException(ErrorCodes.IdempotencyKeyRequired, "A valid Idempotency-Key header is required.", 400);

        var existing = await _db.IdempotencyKeys.FirstOrDefaultAsync(k => k.Role == _user.Role && k.AccountId == _user.Id && k.Key == key, ct);
        if (existing is not null) return Replay(existing, endpoint, requestHash);

        var record = new IdempotencyRecord
        {
            Key = key, Role = _user.Role, AccountId = _user.Id, Endpoint = endpoint, RequestHash = requestHash,
            ExpiresAt = DateTime.UtcNow.AddHours(_retention.IdempotencyHours)
        };
        _db.IdempotencyKeys.Add(record);
        try
        {
            await _db.SaveChangesAsync(ct);
            return new IdempotencyStart(record, false);
        }
        catch (DbUpdateException)
        {
            // Lost the race: another request with the same key inserted first.
            var winner = await _db.IdempotencyKeys.AsNoTracking().FirstAsync(k => k.Role == _user.Role && k.AccountId == _user.Id && k.Key == key, ct);
            return Replay(winner, endpoint, requestHash);
        }
    }

    private static IdempotencyStart Replay(IdempotencyRecord existing, string endpoint, string requestHash)
    {
        if (existing.Endpoint != endpoint || existing.RequestHash != requestHash)
            throw new DomainException(ErrorCodes.IdempotencyKeyReused, "This Idempotency-Key was already used for a different request.", 422);
        if (existing.CompletedAt is null)
            throw new DomainException(ErrorCodes.RequestInProgress, "An identical request is still being processed.", 409);
        return new IdempotencyStart(existing, true);
    }

    public async Task CompleteAsync(IdempotencyRecord record, int statusCode, string? body, CancellationToken ct = default)
    {
        record.ResponseStatusCode = statusCode;
        record.ResponseBody = body;
        record.CompletedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
    }

    /// <summary>If the operation failed, release the key so the client can retry with the same key.</summary>
    public async Task AbandonAsync(IdempotencyRecord record, CancellationToken ct = default)
    {
        _db.IdempotencyKeys.Remove(record);
        await _db.SaveChangesAsync(ct);
    }
}
