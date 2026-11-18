using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;

namespace SmartFix.IntegrationTests;

/// <summary>
/// Mirrors the production <c>SqlServerRetryingExecutionStrategy</c> on SQLite: any strategy with retries enabled makes
/// EF Core reject user-initiated transactions that are not started inside <c>IExecutionStrategy.ExecuteAsync</c>
/// ("does not support user-initiated transactions"). Running the suite with it means the integration tests catch that
/// class of bug without a SQL Server instance, and lets tests exercise real retries by injecting transient errors.
/// </summary>
internal sealed class TestRetryingExecutionStrategy : ExecutionStrategy
{
    public const int MaxRetries = 3;

    public TestRetryingExecutionStrategy(ExecutionStrategyDependencies dependencies)
        : base(dependencies, MaxRetries, TimeSpan.FromMilliseconds(50))
    {
    }

    // SQLITE_BUSY (5) / SQLITE_LOCKED (6) are the SQLite equivalents of a transient SQL Server error.
    protected override bool ShouldRetryOn(Exception exception) => exception is SqliteException { SqliteErrorCode: 5 or 6 };
}

/// <summary>
/// Test-only hook that observes every command before it executes. Tests use it to inject failures at a precise point
/// of a transaction (to prove rollbacks and retries) or to simulate a concurrent writer. The collection runs
/// sequentially, so a single static hook is sufficient; tests reset it in a <c>finally</c> block.
/// </summary>
internal sealed class FaultInjectingCommandInterceptor : DbCommandInterceptor
{
    /// <summary>Invoked with the command that is about to run; throw from it to make that command fail.</summary>
    public static volatile Action<DbCommand>? OnExecuting;

    public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
    {
        OnExecuting?.Invoke(command);
        return base.ReaderExecuting(command, eventData, result);
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        OnExecuting?.Invoke(command);
        return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }

    public override InterceptionResult<int> NonQueryExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<int> result)
    {
        OnExecuting?.Invoke(command);
        return base.NonQueryExecuting(command, eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        OnExecuting?.Invoke(command);
        return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
    }

    public override InterceptionResult<object> ScalarExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<object> result)
    {
        OnExecuting?.Invoke(command);
        return base.ScalarExecuting(command, eventData, result);
    }

    public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<object> result, CancellationToken cancellationToken = default)
    {
        OnExecuting?.Invoke(command);
        return base.ScalarExecutingAsync(command, eventData, result, cancellationToken);
    }

    /// <summary>Makes commands whose SQL contains <paramref name="sqlFragment"/> throw <paramref name="failure"/> (once or every time).</summary>
    public static FaultHandle FailWhenSqlContains(string sqlFragment, Func<Exception> failure, bool once = false)
    {
        var handle = new FaultHandle();
        OnExecuting = command =>
        {
            if (!command.CommandText.Contains(sqlFragment, StringComparison.Ordinal)) return;
            if (once && handle.Fired > 0) return;
            handle.Hit();
            throw failure();
        };
        return handle;
    }

    /// <summary>Removes the hook when disposed and reports how many times the injected failure was thrown.</summary>
    public sealed class FaultHandle : IDisposable
    {
        private int _fired;
        public int Fired => Volatile.Read(ref _fired);
        internal void Hit() => Interlocked.Increment(ref _fired);
        public void Dispose() => OnExecuting = null;
    }
}
