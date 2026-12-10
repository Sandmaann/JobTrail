using JobTrail.Infrastructure.Persistence;

namespace JobTrail.Worker.Database;

/// <summary>
/// Polls until no migrations are pending. The worker never migrates itself; the Api does that on startup.
/// </summary>
public sealed partial class DatabaseReadinessService(
    IServiceScopeFactory scopeFactory,
    DatabaseReadiness readiness,
    TimeProvider timeProvider,
    ILogger<DatabaseReadinessService> logger) : BackgroundService
{
    internal static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var loggedWaiting = false;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var migrator = scope.ServiceProvider.GetRequiredService<IDatabaseMigrator>();
                if (!await migrator.HasPendingMigrationsAsync(stoppingToken))
                {
                    readiness.MarkReady();
                    LogReady(logger);
                    return;
                }

                if (!loggedWaiting)
                {
                    LogWaiting(logger);
                    loggedWaiting = true;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogCheckFailed(logger, ex);
            }

            await Task.Delay(PollInterval, timeProvider, stoppingToken);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Database is ready")]
    private static partial void LogReady(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Waiting for the app to apply database migrations")]
    private static partial void LogWaiting(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Checking the database schema failed; retrying")]
    private static partial void LogCheckFailed(ILogger logger, Exception exception);
}
