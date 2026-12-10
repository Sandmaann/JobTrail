using JobTrail.Application.Activity;
using JobTrail.Application.Scheduling;

namespace JobTrail.Worker.Jobs;

/// <summary>Deletes activity entries older than <c>Activity:RetentionDays</c>.</summary>
public sealed partial class ActivityLogRetentionJob(IActivityService service, ILogger<ActivityLogRetentionJob> logger) : IScheduledJob
{
    public const string JobName = "ActivityLogRetention";

    public string Name => JobName;

    public async Task ExecuteAsync(CancellationToken cancellationToken)
    {
        var deleted = await service.DeleteExpiredAsync(cancellationToken);
        if (deleted > 0)
        {
            LogDeleted(deleted);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Deleted {Count} expired activity entries")]
    private partial void LogDeleted(int count);
}
