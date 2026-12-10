using JobTrail.Application.Scheduling;
using JobTrail.Worker.Scheduling;

namespace JobTrail.Worker.Jobs;

/// <summary>Sample job and liveness signal: records a heartbeat that the health check evaluates.</summary>
public sealed class HeartbeatJob(SchedulerHeartbeat heartbeat, TimeProvider timeProvider) : IScheduledJob
{
    public const string JobName = "Heartbeat";

    public string Name => JobName;

    public Task ExecuteAsync(CancellationToken cancellationToken)
    {
        heartbeat.Beat(timeProvider.GetUtcNow());
        return Task.CompletedTask;
    }
}
