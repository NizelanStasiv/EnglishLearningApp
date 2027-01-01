using System.Data.Common;
using EnglishLearningApp.Application.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Infrastructure.Persistence;

/// <summary>Runs database operations one at a time, away from the calling thread.</summary>
internal sealed class LearningDatabase(
    IDbContextFactory<LearningDbContext> contextFactory,
    LearningDatabaseOptions options,
    ILogger<LearningDatabase> logger) : IDisposable
{
    // EF Core waits without limit for its migration lock.
    private static readonly TimeSpan MigrationTimeout = TimeSpan.FromSeconds(30);

    private static readonly TimeSpan DisposeTimeout = TimeSpan.FromSeconds(5);

    // A caller that saves in two steps starts the second step shortly after the first one ends.
    private static readonly TimeSpan FollowUpPeriod = TimeSpan.FromMilliseconds(250);

    // Not disposed: an operation that outlives Dispose still has to release it.
    private readonly SemaphoreSlim _gate = new(1, 1);

    // Guards the fields below.
    private readonly object _state = new();
    private int _operationCount;
    private long _lastOperationEnd;
    private volatile bool _isClosed;
    private bool _isMigrated;

    public async Task<T> ExecuteAsync<T>(
        Func<LearningDbContext, CancellationToken, Task<T>> operation, CancellationToken cancellationToken)
    {
        lock (_state)
        {
            ThrowIfClosed();
            _operationCount++;
        }

        try
        {
            // The SQLite provider completes its async calls synchronously, which would block the UI thread.
            // Dispose blocks the UI thread, so the end of the operation must not need that thread.
            return await Task.Run(() => ExecuteCoreAsync(operation, cancellationToken), cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            lock (_state)
            {
                _operationCount--;
                _lastOperationEnd = Environment.TickCount64;
                Monitor.PulseAll(_state);
            }
        }
    }

    public Task ExecuteAsync(
        Func<LearningDbContext, CancellationToken, Task> operation, CancellationToken cancellationToken) =>
        ExecuteAsync(
            async (context, token) =>
            {
                await operation(context, token);
                return true;
            },
            cancellationToken);

    /// <summary>
    /// Waits for the accepted operations and for those that follow them immediately, then rejects new ones.
    /// </summary>
    public void Dispose()
    {
        var deadline = Environment.TickCount64 + (long)DisposeTimeout.TotalMilliseconds;
        lock (_state)
        {
            while (!_isClosed)
            {
                var now = Environment.TickCount64;
                var wait = deadline - now;
                if (_operationCount == 0)
                {
                    wait = Math.Min(wait, _lastOperationEnd + (long)FollowUpPeriod.TotalMilliseconds - now);
                }

                if (wait <= 0)
                {
                    break;
                }

                Monitor.Wait(_state, TimeSpan.FromMilliseconds(wait));
            }

            if (!_isClosed && _operationCount > 0)
            {
                logger.LogWarning("{Count} database operations did not finish before closing", _operationCount);
            }

            _isClosed = true;
        }
    }

    private void ThrowIfClosed()
    {
        if (_isClosed)
        {
            throw new StorageException(StorageError.OperationFailed, "The learning data storage is closed.");
        }
    }

    private async Task<T> ExecuteCoreAsync<T>(
        Func<LearningDbContext, CancellationToken, Task<T>> operation, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            // The operation can have waited here while Dispose reached its limit.
            ThrowIfClosed();
            await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
            if (!_isMigrated)
            {
                await MigrateAsync(context, cancellationToken);
                _isMigrated = true;
            }

            return await operation(context, cancellationToken);
        }
        catch (Exception exception) when (IsStorageFailure(exception))
        {
            logger.LogError(exception, "A database operation failed for {DatabasePath}", options.DatabasePath);
            throw new StorageException(
                StorageError.OperationFailed, "The learning data could not be read or saved.", exception);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task MigrateAsync(LearningDbContext context, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(options.DatabasePath))!);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(MigrationTimeout);
        try
        {
            if (!(await context.Database.GetPendingMigrationsAsync(timeout.Token)).Any())
            {
                return;
            }

            await using var processLock = await LockMigrationAsync(timeout.Token);

            // Another instance of the application can have migrated while this one waited.
            var pending = (await context.Database.GetPendingMigrationsAsync(timeout.Token)).ToList();
            if (pending.Count == 0)
            {
                return;
            }

            await RemoveStaleMigrationLockAsync(context, timeout.Token);
            logger.LogInformation("Applying database migrations: {Migrations}", string.Join(", ", pending));
            await context.Database.MigrateAsync(timeout.Token);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("The database migration did not finish in time.", exception);
        }
    }

    /// <summary>
    /// Lets only one instance of the application migrate. The system releases the file when a process ends,
    /// also when the process is killed.
    /// </summary>
    private async Task<FileStream> LockMigrationAsync(CancellationToken cancellationToken)
    {
        const int SharingViolation = 32;
        while (true)
        {
            try
            {
                return new FileStream(
                    options.DatabasePath + ".migration-lock", FileMode.OpenOrCreate, FileAccess.ReadWrite,
                    FileShare.None);
            }
            catch (IOException exception) when ((exception.HResult & 0xFFFF) == SharingViolation)
            {
                await Task.Delay(100, cancellationToken);
            }
        }
    }

    // EF Core keeps a row in its lock table while it migrates, and a killed process does not remove it.
    // The caller holds the migration file, so no running instance owns such a row.
    private async Task RemoveStaleMigrationLockAsync(LearningDbContext context, CancellationToken cancellationToken)
    {
        var tables = await context.Database
            .SqlQueryRaw<int>(
                "SELECT COUNT(*) AS Value FROM sqlite_master WHERE type = 'table' AND name = '__EFMigrationsLock'")
            .SingleAsync(cancellationToken);
        if (tables > 0
            && await context.Database.ExecuteSqlRawAsync("DELETE FROM __EFMigrationsLock", cancellationToken) > 0)
        {
            logger.LogWarning("Removed the migration lock of a process that did not finish");
        }
    }

    // EF Core wraps a busy or locked database in InvalidOperationException.
    // FormatException and InvalidCastException come from a column with a damaged value.
    private static bool IsStorageFailure(Exception exception) =>
        exception is DbException or DbUpdateException or IOException or UnauthorizedAccessException
            or TimeoutException or FormatException or InvalidCastException
        || exception is InvalidOperationException { InnerException: DbException or DbUpdateException };
}
