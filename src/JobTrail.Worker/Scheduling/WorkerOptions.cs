namespace JobTrail.Worker.Scheduling;

public sealed class WorkerOptions
{
    public const string SectionName = "Worker";

    /// <summary>Schedules by job name (case-insensitive).</summary>
    public Dictionary<string, JobScheduleOptions> Jobs { get; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed class JobScheduleOptions
{
    public bool Enabled { get; set; } = true;

    /// <summary>Cron expression with five fields (minute precision), evaluated in the container's local time zone (TZ).</summary>
    public string Cron { get; set; } = string.Empty;
}
