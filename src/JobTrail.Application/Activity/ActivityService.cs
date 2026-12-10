using JobTrail.Application.Persistence;
using JobTrail.Domain.Activity;
using JobTrail.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace JobTrail.Application.Activity;

/// <summary>
/// Filter for the activity history. <c>From</c> is inclusive, <c>To</c> exclusive; <c>Search</c> looks in the name and the
/// changed values. <c>Page</c> starts at 1.
/// </summary>
public sealed record ActivityQuery(
    ActivityArea? Area = null,
    ActivityAction? Action = null,
    Guid? ApplicationId = null,
    Guid? CompanyId = null,
    DateTimeOffset? From = null,
    DateTimeOffset? To = null,
    string? Search = null,
    int Page = 1,
    int PageSize = ActivityQuery.DefaultPageSize)
{
    public const int DefaultPageSize = 50;

    public const int MaxPageSize = 200;
}

/// <summary>Page a link of an activity entry opens.</summary>
public enum ActivityLinkTarget
{
    Application,
    Company,
    Posting,
}

/// <summary>
/// One entry of the activity history. <c>LinkTarget</c>/<c>LinkId</c> point to the related application, company or posting
/// if it still exists.
/// </summary>
public sealed record ActivitySummary(
    Guid Id,
    DateTimeOffset CreatedAt,
    ActivityAction Action,
    ActivityArea Area,
    string? EntityType,
    Guid? EntityId,
    string? DisplayName,
    IReadOnlyList<ActivityChange> Changes,
    ActivityLinkTarget? LinkTarget,
    Guid? LinkId);

public sealed record ActivityPage(IReadOnlyList<ActivitySummary> Items, int TotalCount, int Page, int PageSize, int RetentionDays);

/// <summary>Reading, explicit entries (login) and housekeeping of the activity history.</summary>
public interface IActivityService
{
    Task<ActivityPage> ListAsync(ActivityQuery query, CancellationToken cancellationToken);

    /// <summary>Records an account action (login, failed login).</summary>
    Task RecordAccountAsync(ActivityAction action, CancellationToken cancellationToken);

    /// <summary>Deletes entries older than the retention period and returns how many were deleted.</summary>
    Task<int> DeleteExpiredAsync(CancellationToken cancellationToken);
}

internal sealed class ActivityService(IJobTrailDbContext db, IOptions<ActivityOptions> options, TimeProvider time) : IActivityService
{
    public async Task<ActivityPage> ListAsync(ActivityQuery query, CancellationToken cancellationToken)
    {
        if (query.Page < 1 || query.PageSize < 1 || query.PageSize > ActivityQuery.MaxPageSize)
        {
            throw new DomainException(DomainErrorCodes.OutOfRange, $"Page must be at least 1 and page size between 1 and {ActivityQuery.MaxPageSize}.");
        }

        var entries = db.ActivityEntries.AsNoTracking();
        if (query.Area is { } area)
        {
            entries = entries.Where(e => e.Area == area);
        }

        if (query.Action is { } action)
        {
            entries = entries.Where(e => e.Action == action);
        }

        if (query.ApplicationId is { } applicationId)
        {
            entries = entries.Where(e => e.ApplicationId == applicationId);
        }

        if (query.CompanyId is { } companyId)
        {
            entries = entries.Where(e => e.CompanyId == companyId);
        }

        if (query.From is { } from)
        {
            entries = entries.Where(e => e.CreatedAt >= from);
        }

        if (query.To is { } to)
        {
            entries = entries.Where(e => e.CreatedAt < to);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = $"%{query.Search.Trim()}%";
            entries = entries.Where(e => EF.Functions.Like(e.DisplayName, pattern)
                || e.Changes.Any(c => EF.Functions.Like(c.OldValue, pattern) || EF.Functions.Like(c.NewValue, pattern)));
        }

        var total = await entries.CountAsync(cancellationToken);
        var page = await entries
            .OrderByDescending(e => e.CreatedAt).ThenByDescending(e => e.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        var links = await LinksAsync(page, cancellationToken);
        var items = page.Select(e =>
        {
            var link = Link(e, links);
            return new ActivitySummary(e.Id, e.CreatedAt, e.Action, e.Area, e.EntityType, e.EntityId, e.DisplayName, e.Changes, link?.Target, link?.Id);
        }).ToList();
        return new ActivityPage(items, total, query.Page, query.PageSize, options.Value.RetentionDays);
    }

    public async Task RecordAccountAsync(ActivityAction action, CancellationToken cancellationToken)
    {
        db.ActivityEntries.Add(new ActivityEntry(time.GetUtcNow(), action, ActivityArea.Account));
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<int> DeleteExpiredAsync(CancellationToken cancellationToken)
    {
        var cutoff = time.GetUtcNow().AddDays(-options.Value.RetentionDays);
        return db.ActivityEntries.Where(e => e.CreatedAt < cutoff).ExecuteDeleteAsync(cancellationToken);
    }

    private static (ActivityLinkTarget Target, Guid Id)? Link(ActivityEntry e, ExistingRecords existing) => e.Area switch
    {
        ActivityArea.Application or ActivityArea.HistoryEntry when e.ApplicationId is { } id && existing.Applications.Contains(id)
            => (ActivityLinkTarget.Application, id),
        ActivityArea.Company or ActivityArea.Contact when e.CompanyId is { } id && existing.Companies.Contains(id)
            => (ActivityLinkTarget.Company, id),
        ActivityArea.Posting when e.EntityId is { } id && existing.Postings.Contains(id)
            => (ActivityLinkTarget.Posting, id),
        _ => null,
    };

    private async Task<ExistingRecords> LinksAsync(List<ActivityEntry> page, CancellationToken cancellationToken)
    {
        var applicationIds = page.Where(e => e.ApplicationId != null).Select(e => e.ApplicationId!.Value).Distinct().ToList();
        var companyIds = page.Where(e => e.CompanyId != null).Select(e => e.CompanyId!.Value).Distinct().ToList();
        var postingIds = page.Where(e => e.Area == ActivityArea.Posting && e.EntityId != null).Select(e => e.EntityId!.Value).Distinct().ToList();
        return new ExistingRecords(
            (await db.Applications.IncludeArchived().Where(a => applicationIds.Contains(a.Id)).Select(a => a.Id).ToListAsync(cancellationToken)).ToHashSet(),
            (await db.Companies.IncludeArchived().Where(c => companyIds.Contains(c.Id)).Select(c => c.Id).ToListAsync(cancellationToken)).ToHashSet(),
            (await db.JobPostings.IncludeArchived().Where(p => postingIds.Contains(p.Id)).Select(p => p.Id).ToListAsync(cancellationToken)).ToHashSet());
    }

    private sealed record ExistingRecords(HashSet<Guid> Applications, HashSet<Guid> Companies, HashSet<Guid> Postings);
}
