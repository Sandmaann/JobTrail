using JobTrail.Worker.Scheduling;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace JobTrail.Worker.Health;

/// <summary>
/// Healthy while the heartbeat job keeps running. Before the first beat (database not ready yet, first
/// minute not reached) the worker gets a grace period after startup.
/// </summary>
public sealed class SchedulerHealthCheck(SchedulerHeartbeat heartbeat, TimeProvider timeProvider) : IHealthCheck
{
    public const string Name = "scheduler";
    internal static readonly TimeSpan MaxHeartbeatAge = TimeSpan.FromMinutes(3);

    private readonly DateTimeOffset _startedAt = timeProvider.GetUtcNow();

    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();
        var reference = heartbeat.LastBeat ?? _startedAt;
        var result = now - reference <= MaxHeartbeatAge
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy($"No scheduler heartbeat for more than {MaxHeartbeatAge.TotalMinutes} minutes.");
        return Task.FromResult(result);
    }
}
