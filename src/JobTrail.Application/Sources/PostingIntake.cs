using JobTrail.Application.Capture;
using JobTrail.Application.Persistence;
using JobTrail.Domain.Companies;
using JobTrail.Domain.Postings;
using Microsoft.EntityFrameworkCore;

namespace JobTrail.Application.Sources;

/// <summary>Takes fetched postings into the database. Changes are saved by the caller.</summary>
public interface IPostingIntake
{
    /// <summary>True when a posting with the same source and external ID, or the same link, is stored or pending.</summary>
    Task<bool> IsKnownAsync(string source, SourcePosting posting, CancellationToken cancellationToken);

    /// <summary>
    /// Adds a posting that is not known yet: as a new sighting of the same job of the same company (similar title, same
    /// place), or as a new posting, which is dismissed right away when <paramref name="filter"/> is set.
    /// </summary>
    Task<IntakeResult> AddAsync(string source, SourcePosting posting, PostingFilter? filter, CancellationToken cancellationToken);
}

/// <summary>
/// Known postings (same source and external ID, or same link) are skipped. Otherwise the company is found by name or
/// alias, or created. A posting of that company for the same job (<see cref="PostingMatch"/>) gets a new sighting and
/// keeps its status; otherwise the posting is added as new to the inbox.
/// </summary>
public enum IntakeResult
{
    NewPosting,
    Sighting,
    Filtered,
}

internal sealed class PostingIntake(IJobTrailDbContext db, TimeProvider time) : IPostingIntake
{
    public Task<bool> IsKnownAsync(string source, SourcePosting posting, CancellationToken cancellationToken) =>
        IsKnownAsync(source, posting.ExternalId, Url(posting), cancellationToken);

    public async Task<IntakeResult> AddAsync(string source, SourcePosting posting, PostingFilter? filter, CancellationToken cancellationToken)
    {
        var url = Url(posting);
        var company = await CompanyAsync(posting.CompanyName, cancellationToken);
        var now = time.GetUtcNow();
        if (await SameJobAsync(company.Id, posting, cancellationToken) is { } existing)
        {
            existing.AddSighting(source, url, now, posting.RawData, posting.ExternalId);
            return IntakeResult.Sighting;
        }

        var added = new JobPosting(
            company.Id,
            new JobPostingDetails(posting.Title, posting.Location, posting.Remote, posting.Salary, posting.Description),
            now,
            PostingStatus.New);
        added.AddSighting(source, url, now, posting.RawData, posting.ExternalId);
        if (posting.NeedsResearch)
        {
            added.MarkForResearch();
        }

        db.JobPostings.Add(added);
        if (filter is not null)
        {
            added.DismissByFilter(filter);
            return IntakeResult.Filtered;
        }

        return IntakeResult.NewPosting;
    }

    private async Task<JobPosting?> SameJobAsync(Guid companyId, SourcePosting posting, CancellationToken cancellationToken)
    {
        var stored = await db.JobPostings.IncludeArchived().Where(p => p.CompanyId == companyId).ToListAsync(cancellationToken);
        return stored.Concat(db.JobPostings.Local.Where(p => p.CompanyId == companyId))
            .Distinct()
            .OrderBy(p => p.CreatedAt)
            .FirstOrDefault(p => PostingMatch.IsSameJob(p.Title, p.Location, posting.Title, posting.Location));
    }

    private static string? Url(SourcePosting posting) => PostingUrl.Normalize(posting.Url) is null ? null : posting.Url!.Trim();

    private async Task<bool> IsKnownAsync(string source, string externalId, string? url, CancellationToken cancellationToken)
    {
        var id = externalId.Trim();
        var local = db.JobPostings.Local.SelectMany(p => p.Sightings);
        if (local.Any(s => s.Source == source && s.ExternalId == id)
            || await db.JobPostings.IncludeArchived().SelectMany(p => p.Sightings)
                .AnyAsync(s => s.Source == source && s.ExternalId == id, cancellationToken))
        {
            return true;
        }

        if (PostingUrl.SearchPrefix(url) is not { } prefix)
        {
            return false;
        }

        var normalized = PostingUrl.Normalize(url);
        var candidates = await db.JobPostings.IncludeArchived().SelectMany(p => p.Sightings)
            .Where(s => s.Url != null && s.Url.StartsWith(prefix))
            .Select(s => s.Url)
            .ToListAsync(cancellationToken);
        return candidates.Concat(local.Select(s => s.Url)).Any(u => PostingUrl.Normalize(u) == normalized);
    }

    private async Task<Company> CompanyAsync(string name, CancellationToken cancellationToken)
    {
        var normalized = CompanyName.Normalize(name);
        // added earlier in this run and not saved yet
        if (db.Companies.Local.FirstOrDefault(c => c.NormalizedName == normalized || c.Aliases.Contains(normalized)) is { } pending)
        {
            return pending;
        }

        var company = await db.Companies.IncludeArchived()
            .Where(c => c.NormalizedName == normalized || c.Aliases.Contains(normalized))
            .OrderBy(c => c.NormalizedName != normalized)
            .ThenBy(c => c.ArchivedAt != null)
            .FirstOrDefaultAsync(cancellationToken);
        if (company is null)
        {
            company = new Company(name, CompanyKind.Employer);
            db.Companies.Add(company);
        }

        return company;
    }
}
