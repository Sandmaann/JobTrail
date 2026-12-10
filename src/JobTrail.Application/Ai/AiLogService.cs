using JobTrail.Application.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace JobTrail.Application.Ai;

/// <summary>Housekeeping of the AI log.</summary>
public interface IAiLogService
{
    /// <summary>Deletes all entries and returns how many were deleted.</summary>
    Task<int> DeleteAllAsync(CancellationToken cancellationToken);

    /// <summary>Deletes entries older than the retention period and returns how many were deleted.</summary>
    Task<int> DeleteExpiredAsync(CancellationToken cancellationToken);
}

internal sealed class AiLogService(IJobTrailDbContext db, IOptions<AiOptions> options, TimeProvider timeProvider) : IAiLogService
{
    public Task<int> DeleteAllAsync(CancellationToken cancellationToken) =>
        db.AiCallLogs.ExecuteDeleteAsync(cancellationToken);

    public Task<int> DeleteExpiredAsync(CancellationToken cancellationToken)
    {
        var cutoff = timeProvider.GetUtcNow().AddDays(-options.Value.LogRetentionDays);
        return db.AiCallLogs.Where(l => l.CreatedAt < cutoff).ExecuteDeleteAsync(cancellationToken);
    }
}
