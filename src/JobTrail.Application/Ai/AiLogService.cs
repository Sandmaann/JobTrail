using JobTrail.Application.Common;
using JobTrail.Application.Persistence;
using JobTrail.Domain.Ai;
using JobTrail.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace JobTrail.Application.Ai;

/// <summary>Reading and housekeeping of the AI log.</summary>
public interface IAiLogService
{
    Task<AiLogPage> ListAsync(AiLogQuery query, CancellationToken cancellationToken);

    Task<AiLogEntry> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Deletes all entries and returns how many were deleted.</summary>
    Task<int> DeleteAllAsync(CancellationToken cancellationToken);

    /// <summary>Deletes entries older than the retention period and returns how many were deleted.</summary>
    Task<int> DeleteExpiredAsync(CancellationToken cancellationToken);
}

internal sealed class AiLogService(IJobTrailDbContext db, IOptions<AiOptions> options, TimeProvider timeProvider) : IAiLogService
{
    public async Task<AiLogPage> ListAsync(AiLogQuery query, CancellationToken cancellationToken)
    {
        if (query.Page < 1 || query.PageSize < 1 || query.PageSize > AiLogQuery.MaxPageSize)
        {
            throw new DomainException(DomainErrorCodes.OutOfRange, $"Page must be at least 1 and page size between 1 and {AiLogQuery.MaxPageSize}.");
        }

        var logs = db.AiCallLogs.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Purpose))
        {
            logs = logs.Where(l => l.Purpose == query.Purpose);
        }

        if (query.Succeeded is { } succeeded)
        {
            logs = logs.Where(l => l.Succeeded == succeeded);
        }

        if (query.From is { } from)
        {
            logs = logs.Where(l => l.CreatedAt >= from);
        }

        if (query.To is { } to)
        {
            logs = logs.Where(l => l.CreatedAt < to);
        }

        var total = await logs.CountAsync(cancellationToken);
        var items = await logs
            .OrderByDescending(l => l.CreatedAt)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(l => new AiLogSummary(
                l.Id, l.CreatedAt, l.Purpose, l.RelatedEntityType, l.RelatedEntityId, l.Provider, l.Model,
                l.DurationMs, l.InputTokens, l.OutputTokens, l.EstimatedCostUsd, l.Succeeded, l.ErrorCode))
            .ToListAsync(cancellationToken);
        var purposes = await db.AiCallLogs.Select(l => l.Purpose).Distinct().OrderBy(p => p).ToListAsync(cancellationToken);

        // Summed in memory: SQLite cannot sum decimals, and the log holds at most the retention period.
        var figures = await logs
            .Select(l => new CallFigures(l.Purpose, l.InputTokens, l.OutputTokens, l.EstimatedCostUsd, l.DurationMs))
            .ToListAsync(cancellationToken);
        var byPurpose = figures
            .GroupBy(f => f.Purpose)
            .Select(g => new AiLogPurposeTotals(g.Key, Sum(g)))
            .OrderByDescending(p => p.Totals.EstimatedCostUsd)
            .ThenByDescending(p => p.Totals.Calls)
            .ThenBy(p => p.Purpose, StringComparer.Ordinal)
            .ToList();

        return new AiLogPage(
            items, total, query.Page, query.PageSize, purposes, options.Value.LogRetentionDays, Sum(figures), byPurpose);
    }

    private sealed record CallFigures(string Purpose, int? InputTokens, int? OutputTokens, decimal? EstimatedCostUsd, int DurationMs);

    private static AiLogTotals Sum(IEnumerable<CallFigures> figures)
    {
        var list = figures as IReadOnlyCollection<CallFigures> ?? figures.ToList();
        return new AiLogTotals(
            list.Count,
            list.Sum(f => (long)(f.InputTokens ?? 0)),
            list.Sum(f => (long)(f.OutputTokens ?? 0)),
            list.Sum(f => f.EstimatedCostUsd ?? 0m),
            list.Sum(f => (long)f.DurationMs));
    }

    public async Task<AiLogEntry> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var l = await db.AiCallLogs.AsNoTracking().FirstOrDefaultAsync(l => l.Id == id, cancellationToken)
            ?? throw new NotFoundException("AI log entry");
        return ToEntry(l);
    }

    public Task<int> DeleteAllAsync(CancellationToken cancellationToken) =>
        db.AiCallLogs.ExecuteDeleteAsync(cancellationToken);

    public Task<int> DeleteExpiredAsync(CancellationToken cancellationToken)
    {
        var cutoff = timeProvider.GetUtcNow().AddDays(-options.Value.LogRetentionDays);
        return db.AiCallLogs.Where(l => l.CreatedAt < cutoff).ExecuteDeleteAsync(cancellationToken);
    }

    private static AiLogEntry ToEntry(AiCallLog l) => new(
        l.Id, l.CreatedAt, l.Purpose, l.RelatedEntityType, l.RelatedEntityId, l.Provider, l.Model, l.Instructions, l.Input,
        l.Response, l.DurationMs, l.InputTokens, l.OutputTokens, l.EstimatedCostUsd, l.Succeeded, l.ErrorCode, l.ErrorMessage);
}
