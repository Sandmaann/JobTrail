using JobTrail.Application.ServerLogs;
using JobTrail.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace JobTrail.Infrastructure.Logging;

/// <summary>
/// Saves queued server log entries in batches and prunes the log about once an hour. Failures go to the console only
/// (this category is not written to the database).
/// </summary>
internal sealed partial class ServerLogWriter(
    ServerLogQueue queue,
    IServiceScopeFactory scopes,
    TimeProvider timeProvider,
    ILogger<ServerLogWriter> logger) : BackgroundService
{
    public const int BatchSize = 100;

    public static readonly TimeSpan PruneInterval = TimeSpan.FromHours(1);

    private DateTimeOffset _lastPrune = DateTimeOffset.MinValue;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (await queue.Reader.WaitToReadAsync(stoppingToken))
            {
                await SaveBatchAsync(CancellationToken.None);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down: save what is left.
            await SaveBatchAsync(CancellationToken.None);
        }
    }

    /// <summary>Saves up to <see cref="BatchSize"/> waiting entries; prunes when it is due.</summary>
    internal async Task SaveBatchAsync(CancellationToken cancellationToken)
    {
        var batch = new List<Domain.ServerLogs.ServerLogEntry>(BatchSize);
        while (batch.Count < BatchSize && queue.Reader.TryRead(out var entry))
        {
            batch.Add(entry);
        }

        if (batch.Count == 0)
        {
            return;
        }

        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<JobTrailDbContext>();
            db.ServerLogEntries.AddRange(batch);
            await db.SaveChangesAsync(cancellationToken);

            var now = timeProvider.GetUtcNow();
            if (now - _lastPrune >= PruneInterval)
            {
                _lastPrune = now;
                await scope.ServiceProvider.GetRequiredService<IServerLogService>().PruneAsync(cancellationToken);
            }
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            LogSaveFailed(e, batch.Count);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not save {Count} server log entries")]
    private partial void LogSaveFailed(Exception exception, int count);
}
