using JobTrail.Application.Ai;
using JobTrail.Application.Scheduling;

namespace JobTrail.Worker.Jobs;

/// <summary>Deletes AI log entries older than <c>Ai:LogRetentionDays</c>.</summary>
public sealed partial class AiLogRetentionJob(IAiLogService service, ILogger<AiLogRetentionJob> logger) : IScheduledJob
{
    public const string JobName = "AiLogRetention";

    public string Name => JobName;

    public async Task ExecuteAsync(CancellationToken cancellationToken)
    {
        var deleted = await service.DeleteExpiredAsync(cancellationToken);
        if (deleted > 0)
        {
            LogDeleted(deleted);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Deleted {Count} expired AI log entries")]
    private partial void LogDeleted(int count);
}
