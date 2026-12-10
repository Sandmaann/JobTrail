using JobTrail.Worker.Database;
using JobTrail.Worker.Health;
using JobTrail.Worker.Scheduling;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Time.Testing;

namespace JobTrail.Worker.Tests;

public sealed class HealthCheckTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 1, 5, 10, 0, 0, TimeSpan.Zero));
    private readonly SchedulerHeartbeat _heartbeat = new();

    [Fact]
    public async Task Scheduler_is_healthy_during_the_grace_period_before_the_first_beat()
    {
        var check = new SchedulerHealthCheck(_heartbeat, _time);
        _time.Advance(TimeSpan.FromMinutes(2));

        Assert.Equal(HealthStatus.Healthy, await StatusAsync(check));
    }

    [Fact]
    public async Task Scheduler_is_unhealthy_when_no_beat_arrives_after_the_grace_period()
    {
        var check = new SchedulerHealthCheck(_heartbeat, _time);
        _time.Advance(SchedulerHealthCheck.MaxHeartbeatAge + TimeSpan.FromSeconds(1));

        Assert.Equal(HealthStatus.Unhealthy, await StatusAsync(check));
    }

    [Fact]
    public async Task Scheduler_is_healthy_with_a_recent_beat_and_unhealthy_with_a_stale_one()
    {
        var check = new SchedulerHealthCheck(_heartbeat, _time);
        _time.Advance(TimeSpan.FromMinutes(10));
        _heartbeat.Beat(_time.GetUtcNow());

        Assert.Equal(HealthStatus.Healthy, await StatusAsync(check));

        _time.Advance(SchedulerHealthCheck.MaxHeartbeatAge + TimeSpan.FromSeconds(1));
        Assert.Equal(HealthStatus.Unhealthy, await StatusAsync(check));
    }

    [Fact]
    public async Task Database_check_follows_readiness()
    {
        var readiness = new DatabaseReadiness();
        var check = new DatabaseReadyHealthCheck(readiness);

        Assert.Equal(HealthStatus.Unhealthy, await StatusAsync(check));

        readiness.MarkReady();
        Assert.Equal(HealthStatus.Healthy, await StatusAsync(check));
    }

    private static async Task<HealthStatus> StatusAsync(IHealthCheck check) =>
        (await check.CheckHealthAsync(new HealthCheckContext(), TestContext.Current.CancellationToken)).Status;
}
