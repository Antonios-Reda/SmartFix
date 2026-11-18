using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using SmartFix.Application.Common.Interfaces;

namespace SmartFix.Application.Common.Persistence;

/// <summary>
/// Runs a unit of work inside an explicit database transaction <b>through the provider's execution strategy</b>.
/// Retrying strategies (SqlServerRetryingExecutionStrategy, enabled by <c>EnableRetryOnFailure</c>) reject
/// transactions that are started outside <see cref="IExecutionStrategy.ExecuteAsync"/>; running the whole unit through
/// the strategy turns it into a retriable block instead: after a transient failure the transaction is rolled back
/// and the complete operation is executed again.
/// </summary>
public static class TransactionExtensions
{
    /// <summary>
    /// Executes <paramref name="operation"/> inside a transaction that is committed when the delegate completes and
    /// rolled back when it throws; the original exception is rethrown unchanged. Because the strategy may run the
    /// delegate more than once, callers must load and create everything they persist <i>inside</i> it: a retried
    /// attempt starts from an empty change tracker so that entities left behind by the rolled-back attempt are not
    /// saved a second time.
    /// </summary>
    public static async Task<TResult> ExecuteInTransactionAsync<TResult>(this IAppDbContext db,
        Func<CancellationToken, Task<TResult>> operation, CancellationToken cancellationToken = default)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        var attempt = 0;
        return await strategy.ExecuteAsync(async ct =>
        {
            if (attempt++ > 0) db.ChangeTracker.Clear();

            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            try
            {
                var result = await operation(ct);
                await transaction.CommitAsync(ct);
                return result;
            }
            catch
            {
                await RollbackQuietlyAsync(transaction);
                throw;
            }
        }, cancellationToken);
    }

    /// <inheritdoc cref="ExecuteInTransactionAsync{TResult}"/>
    public static Task ExecuteInTransactionAsync(this IAppDbContext db, Func<CancellationToken, Task> operation,
        CancellationToken cancellationToken = default)
        => db.ExecuteInTransactionAsync(async ct =>
        {
            await operation(ct);
            return true;
        }, cancellationToken);

    private static async Task RollbackQuietlyAsync(IDbContextTransaction transaction)
    {
        try
        {
            await transaction.RollbackAsync();
        }
        catch
        {
            // The connection may already be gone (that is what a transient failure looks like). The caller must see
            // the original exception, and disposing an uncommitted transaction discards it anyway.
        }
    }
}
