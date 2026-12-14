using JobTrail.Application.Common;
using JobTrail.Application.Persistence;
using JobTrail.Domain.Postings;
using Microsoft.EntityFrameworkCore;

namespace JobTrail.Application.Postings;

internal sealed class JobPostingService(IJobTrailDbContext db, TimeProvider time) : IJobPostingService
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
