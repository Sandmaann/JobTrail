using JobTrail.Application.Capture;
using JobTrail.Application.Persistence;
using JobTrail.Domain.Companies;
using JobTrail.Domain.Postings;
using Microsoft.EntityFrameworkCore;

namespace JobTrail.Application.Sources;

/// <summary>Takes fetched postings into the database. Changes are saved by the caller.</summary>
public interface IPostingIntake
{
    /// <summary>True when the posting was not known (by source and external ID, or by link) and has been added.</summary>
    Task<bool> AddAsync(string source, SourcePosting posting, CancellationToken cancellationToken);
}

/// <summary>
/// Known postings (same source and external ID, or same link) are skipped. Otherwise the company is found by name or
/// alias, or created, and the posting is added as new to the inbox.
/// </summary>
internal sealed class PostingIntake(IJobTrailDbContext db, TimeProvider time) : IPostingIntake
{
    public async Task<bool> AddAsync(string source, SourcePosting posting, CancellationToken cancellationToken)
    {
        var url = PostingUrl.Normalize(posting.Url) is null ? null : posting.Url!.Trim();
        if (await IsKnownAsync(source, posting.ExternalId, url, cancellationToken))
        {
            return false;
        }

        var company = await CompanyAsync(posting.CompanyName, cancellationToken);
        var now = time.GetUtcNow();
        var added = new JobPosting(
            company.Id,
            new JobPostingDetails(posting.Title, posting.Location, posting.Remote, posting.Salary, posting.Description),
            now,
            PostingStatus.New);
        added.AddSighting(source, url, now, posting.RawData, posting.ExternalId);
        db.JobPostings.Add(added);
        return true;
    }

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
