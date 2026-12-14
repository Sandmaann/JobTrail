using System.Text.Json;
using JobTrail.Application.Persistence;
using JobTrail.Domain.Common;
using JobTrail.Domain.ServerLogs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace JobTrail.Application.ServerLogs;

/// <summary>Reading and housekeeping of the server log.</summary>
public interface IServerLogService
{
    Task<ServerLogPage> ListAsync(ServerLogQuery query, CancellationToken cancellationToken);

    /// <summary>Deletes all entries and returns how many were deleted.</summary>
    Task<int> DeleteAllAsync(CancellationToken cancellationToken);

    /// <summary>Deletes entries older than the retention period and the oldest above the maximum count.</summary>
    Task<int> PruneAsync(CancellationToken cancellationToken);
}

internal sealed class ServerLogService(IJobTrailDbContext db, IOptions<ServerLogOptions> options, TimeProvider timeProvider)
    : IServerLogService
{
    public async Task<ServerLogPage> ListAsync(ServerLogQuery query, CancellationToken cancellationToken)
    {
        if (query.Page < 1 || query.PageSize < 1 || query.PageSize > ServerLogQuery.MaxPageSize)
        {
            throw new DomainException(DomainErrorCodes.OutOfRange, $"Page must be at least 1 and page size between 1 and {ServerLogQuery.MaxPageSize}.");
        }

        var entries = db.ServerLogEntries.AsNoTracking();
        if (query.MinLevel is { } minLevel)
        {
            var levels = Enum.GetValues<ServerLogLevel>().Where(l => l >= minLevel).ToList();
            entries = entries.Where(e => levels.Contains(e.Level));
        }

        if (query.Source is { } source)
        {
            entries = entries.Where(e => e.Source == source);
        }

        if (!string.IsNullOrWhiteSpace(query.Category))
        {
            entries = entries.Where(e => e.Category == query.Category);
        }

        var total = await entries.CountAsync(cancellationToken);
        var items = await entries
            .OrderByDescending(e => e.CreatedAt)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);
        var categories = await db.ServerLogEntries.Select(e => e.Category).Distinct().OrderBy(c => c).ToListAsync(cancellationToken);

        return new ServerLogPage(
            items.Select(ToItem).ToList(), total, query.Page, query.PageSize, categories, options.Value.RetentionDays, options.Value.MaxEntries);
    }

    public Task<int> DeleteAllAsync(CancellationToken cancellationToken) =>
        db.ServerLogEntries.ExecuteDeleteAsync(cancellationToken);

    public async Task<int> PruneAsync(CancellationToken cancellationToken)
    {
        var cutoff = timeProvider.GetUtcNow().AddDays(-options.Value.RetentionDays);
        var deleted = await db.ServerLogEntries.Where(e => e.CreatedAt < cutoff).ExecuteDeleteAsync(cancellationToken);

        var oldestKept = await db.ServerLogEntries
            .OrderByDescending(e => e.CreatedAt)
            .Skip(options.Value.MaxEntries - 1)
            .Select(e => (DateTimeOffset?)e.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
        if (oldestKept is { } keepFrom)
        {
            deleted += await db.ServerLogEntries.Where(e => e.CreatedAt < keepFrom).ExecuteDeleteAsync(cancellationToken);
        }

        return deleted;
    }

    private static ServerLogItem ToItem(ServerLogEntry e) =>
        new(e.Id, e.CreatedAt, e.Level, e.Source, e.Category, e.Message, e.Template, ReadProperties(e.Properties), e.Exception);

    private static Dictionary<string, string?>? ReadProperties(string? json)
    {
        if (json is null)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string?>>(json);
        }
        catch (JsonException)
        {
            // Cut to its maximum length, the JSON may be incomplete; the message still has the values.
            return null;
        }
    }
}
