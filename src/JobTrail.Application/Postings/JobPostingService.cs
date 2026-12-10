using JobTrail.Application.Common;
using JobTrail.Application.Persistence;
using JobTrail.Domain.Postings;
using Microsoft.EntityFrameworkCore;

namespace JobTrail.Application.Postings;

internal sealed class JobPostingService(IJobTrailDbContext db, TimeProvider time) : IJobPostingService
{
    public async Task<JobPostingResponse> GetAsync(Guid id, CancellationToken cancellationToken) =>
        (await FindAsync(id, cancellationToken)).ToResponse();

    public async Task<JobPostingResponse> UpdateAsync(Guid id, JobPostingInput input, CancellationToken cancellationToken)
    {
        var posting = await FindAsync(id, cancellationToken);
        posting.UpdateDetails(input.ToDetails());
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
