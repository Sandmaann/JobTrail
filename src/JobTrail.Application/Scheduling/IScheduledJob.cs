namespace JobTrail.Application.Scheduling;

/// <summary>
/// A job the worker runs on a schedule. The schedule (cron expression, enabled flag) comes from
/// configuration under <c>Worker:Jobs:&lt;Name&gt;</c>. A job never runs twice in parallel.
/// </summary>
public interface IScheduledJob
{
    /// <summary>Unique name, also the configuration key.</summary>
    string Name { get; }

    Task ExecuteAsync(CancellationToken cancellationToken);
}
