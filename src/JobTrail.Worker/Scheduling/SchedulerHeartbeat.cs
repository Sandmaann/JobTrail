namespace JobTrail.Worker.Scheduling;

/// <summary>Last time the scheduler proved it is alive (written by <see cref="Jobs.HeartbeatJob"/>).</summary>
public sealed class SchedulerHeartbeat
{
    private long _lastBeatTicks;

    public DateTimeOffset? LastBeat
    {
        get
        {
            var ticks = Interlocked.Read(ref _lastBeatTicks);
            return ticks == 0 ? null : new DateTimeOffset(ticks, TimeSpan.Zero);
        }
    }

    public void Beat(DateTimeOffset now) => Interlocked.Exchange(ref _lastBeatTicks, now.UtcTicks);
}
