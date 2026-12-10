using Cronos;
using JobTrail.Application.Scheduling;
using JobTrail.Worker.Database;
using Microsoft.Extensions.Options;

namespace JobTrail.Worker.Scheduling;

/// <summary>
/// Runs every registered <see cref="IScheduledJob"/> according to its cron schedule. Each job has its own
/// sequential loop, so a job never overlaps with itself; the next run is computed after the previous one ends.
/// A failing job is logged and runs again at its next occurrence.
/// </summary>
public sealed partial class SchedulerService(
    IServiceScopeFactory scopeFactory,
    IOptions<WorkerOptions> options,
    DatabaseReadiness databaseReadiness,
    TimeProvider timeProvider,
    ILogger<SchedulerService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await databaseReadiness.WaitAsync(stoppingToken);

        var loops = new List<Task>();
        foreach (var jobName in GetRegisteredJobNames())
        {
            if (!options.Value.Jobs.TryGetValue(jobName, out var schedule))
            {
                LogNoSchedule(logger, jobName);
                continue;
            }

            if (!schedule.Enabled)
            {
                LogDisabled(logger, jobName);
                continue;
            }

            var cron = CronExpression.Parse(schedule.Cron, CronFormat.Standard);
            LogScheduled(logger, jobName, schedule.Cron);
            loops.Add(RunScheduleAsync(jobName, cron, stoppingToken));
        }

        await Task.WhenAll(loops);
    }

    private List<string> GetRegisteredJobNames()
    {
        using var scope = scopeFactory.CreateScope();
        return scope.ServiceProvider.GetServices<IScheduledJob>().Select(j => j.Name).ToList();
    }

    private async Task RunScheduleAsync(string jobName, CronExpression cron, CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var now = timeProvider.GetUtcNow();
            var next = cron.GetNextOccurrence(now, timeProvider.LocalTimeZone);
            if (next is null)
            {
                return;
            }

            await Task.Delay(next.Value - now, timeProvider, stoppingToken);
            await RunOnceAsync(jobName, stoppingToken);
        }
    }

    private async Task RunOnceAsync(string jobName, CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var job = scope.ServiceProvider.GetServices<IScheduledJob>().Single(j => j.Name == jobName);
            await job.ExecuteAsync(stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            LogJobFailed(logger, ex, jobName);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Job {Job} scheduled with '{Cron}'")]
    private static partial void LogScheduled(ILogger logger, string job, string cron);

    [LoggerMessage(Level = LogLevel.Information, Message = "Job {Job} is disabled")]
    private static partial void LogDisabled(ILogger logger, string job);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Job {Job} has no schedule in Worker:Jobs and will not run")]
    private static partial void LogNoSchedule(ILogger logger, string job);

    [LoggerMessage(Level = LogLevel.Error, Message = "Job {Job} failed")]
    private static partial void LogJobFailed(ILogger logger, Exception exception, string job);
}
