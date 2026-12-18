using JobTrail.Application.Activity;
using JobTrail.Application.Common;
using JobTrail.Application.Persistence;
using JobTrail.Application.Places;
using JobTrail.Domain.Activity;
using JobTrail.Domain.Common;
using JobTrail.Domain.Postings;
using Microsoft.EntityFrameworkCore;

namespace JobTrail.Application.Postings;

internal sealed class JobPostingService(IJobTrailDbContext db, TimeProvider time, ActivityScope activity, PlaceService places)
    : IJobPostingService
{
    public async Task<IReadOnlyList<JobPostingSummary>> ListAsync(
        Guid companyId, bool includeArchived, CancellationToken cancellationToken)
    {
        var postings = await db.JobPostings.IncludeArchived()
            .Where(p => p.CompanyId == companyId && (includeArchived || p.ArchivedAt == null))
            .ToListAsync(cancellationToken);
        var postingIds = postings.Select(p => p.Id).ToList();
        var applications = await db.Applications.IncludeArchived()
            .Where(a => a.JobPostingId != null && postingIds.Contains(a.JobPostingId.Value))
            .Select(a => new { a.Id, PostingId = a.JobPostingId!.Value })
            .ToListAsync(cancellationToken);

        return postings
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new JobPostingSummary(
                p.Id,
                p.Title,
                p.Location,
                p.Sightings.OrderBy(s => s.SeenAt).Select(s => s.Url).FirstOrDefault(u => u != null),
                p.CreatedAt,
                p.ArchivedAt,
                p.Status,
                applications.Where(a => a.PostingId == p.Id).Select(a => a.Id).ToList()))
            .ToList();
    }

    public async Task<IReadOnlyList<SavedPostingSummary>> ListSavedAsync(bool includeArchived, CancellationToken cancellationToken)
    {
        var postings = await db.JobPostings.IncludeArchived()
            .Where(p => includeArchived || p.ArchivedAt == null)
            .Where(p => p.Status == PostingStatus.Interesting)
            .Where(p => !db.Applications.IncludeArchived().Any(a => a.JobPostingId == p.Id))
            .ToListAsync(cancellationToken);
        var companyIds = postings.Select(p => p.CompanyId).Distinct().ToList();
        var companies = await db.Companies.IncludeArchived()
            .Where(c => companyIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);

        return postings
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new SavedPostingSummary(
                p.Id,
                p.Title,
                p.CompanyId,
                companies.GetValueOrDefault(p.CompanyId, string.Empty),
                p.Location,
                p.Sightings.OrderBy(s => s.SeenAt).Select(s => s.Url).FirstOrDefault(u => u != null),
                p.CreatedAt,
                p.ArchivedAt))
            .ToList();
    }

    /// <summary>Dismissed postings grow with every fetch; the inbox shows the latest ones only.</summary>
    internal const int MaxDismissed = 200;

    public async Task<IReadOnlyList<InboxPosting>> ListInboxAsync(bool dismissed, string? source, CancellationToken cancellationToken)
    {
        var status = dismissed ? PostingStatus.Dismissed : PostingStatus.New;
        var query = db.JobPostings.Where(p => p.Status == status);
        if (!string.IsNullOrWhiteSpace(source))
        {
            var name = source.Trim();
            query = query.Where(p => p.Sightings.Any(s => s.Source == name));
        }

        if (dismissed)
        {
            query = query.OrderByDescending(p => p.CreatedAt).Take(MaxDismissed);
        }

        var postings = await query.ToListAsync(cancellationToken);
        var companyIds = postings.Select(p => p.CompanyId).Distinct().ToList();
        var companies = await db.Companies.IncludeArchived()
            .Where(c => companyIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);
        var searchPlace = await db.SearchProfiles.Select(s => s.Location).FirstOrDefaultAsync(cancellationToken);

        return postings
            .OrderBy(p => p.Score is null)
            .ThenByDescending(p => p.Score)
            .ThenByDescending(p => p.CreatedAt)
            .Select(p =>
            {
                var sightings = p.Sightings.OrderBy(s => s.SeenAt).ToList();
                return new InboxPosting(
                    p.Id,
                    p.Title,
                    p.CompanyId,
                    companies.GetValueOrDefault(p.CompanyId, string.Empty),
                    p.Location,
                    places.States(p.Location),
                    places.DistanceKm(searchPlace, p.Location) is { } distance ? (int)Math.Round(distance) : null,
                    p.Remote,
                    sightings.Select(s => s.Url).FirstOrDefault(u => u != null),
                    sightings.Select(s => s.Source).Distinct().ToList(),
                    p.CreatedAt,
                    p.Status,
                    p.Score is { } score ? new PostingScore(score, p.ScoreReasoning, p.ScoreGaps, p.ScoredAt!.Value) : null,
                    p.Filter,
                    p.ToData());
            })
            .ToList();
    }

    public async Task<InboxCount> CountInboxAsync(CancellationToken cancellationToken) =>
        new(await db.JobPostings.CountAsync(p => p.Status == PostingStatus.New, cancellationToken));

    public async Task ArchiveAsync(Guid id, CancellationToken cancellationToken)
    {
        (await FindAsync(id, cancellationToken)).Archive(time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task RestoreAsync(Guid id, CancellationToken cancellationToken)
    {
        (await FindAsync(id, cancellationToken)).Restore();
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<JobPostingResponse> GetAsync(Guid id, CancellationToken cancellationToken) =>
        (await FindAsync(id, cancellationToken)).ToResponse();

    public async Task<JobPostingResponse> UpdateAsync(Guid id, JobPostingInput input, CancellationToken cancellationToken)
    {
        var posting = await FindAsync(id, cancellationToken);
        posting.UpdateDetails(input.ToDetails());
        await db.SaveChangesAsync(cancellationToken);
        return posting.ToResponse();
    }

    public async Task<JobPostingResponse> ChangeStatusAsync(Guid id, PostingStatus status, CancellationToken cancellationToken)
    {
        var posting = await FindAsync(id, cancellationToken);
        posting.ChangeStatus(status);
        await db.SaveChangesAsync(cancellationToken);
        return posting.ToResponse();
    }

    public async Task<MovePostingResult> MoveAsync(Guid id, MovePostingInput input, CancellationToken cancellationToken)
    {
        var posting = await FindAsync(id, cancellationToken);
        var previousId = posting.CompanyId;
        if (input.CompanyId == previousId)
        {
            return new MovePostingResult(posting.ToResponse(), previousId, false);
        }

        var companies = await db.Companies.IncludeArchived()
            .Where(c => c.Id == input.CompanyId || c.Id == previousId)
            .ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);
        if (!companies.TryGetValue(input.CompanyId, out var newName))
        {
            throw new DomainException(DomainErrorCodes.InvalidReference, "Company not found.");
        }

        var applications = await db.Applications.IncludeArchived().Where(a => a.JobPostingId == id).ToListAsync(cancellationToken);
        posting.MoveTo(input.CompanyId);
        applications.ForEach(a => a.MoveTo(input.CompanyId));
        db.ActivityEntries.Add(new ActivityEntry(
            time.GetUtcNow(), ActivityAction.Moved, ActivityArea.Posting, nameof(JobPosting), posting.Id, posting.Title,
            companyId: input.CompanyId, changes: [new ActivityChange("Company", companies.GetValueOrDefault(previousId), newName)]));
        using (activity.Suppress())
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        var previousIsEmpty =
            !await db.Contacts.IncludeArchived().AnyAsync(c => c.CompanyId == previousId, cancellationToken)
            && !await db.JobPostings.IncludeArchived().AnyAsync(p => p.CompanyId == previousId, cancellationToken)
            && !await db.Applications.IncludeArchived().AnyAsync(a => a.CompanyId == previousId, cancellationToken);
        return new MovePostingResult(posting.ToResponse(), previousId, previousIsEmpty);
    }

    public async Task<JobPostingResponse> AddSightingAsync(Guid id, SightingInput input, CancellationToken cancellationToken)
    {
        var posting = await FindAsync(id, cancellationToken);
        posting.AddSighting(input.Source, input.Url, time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return posting.ToResponse();
    }

    private async Task<JobPosting> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await db.JobPostings.IncludeArchived().FirstOrDefaultAsync(p => p.Id == id, cancellationToken)
        ?? throw new NotFoundException("Job posting");
}
