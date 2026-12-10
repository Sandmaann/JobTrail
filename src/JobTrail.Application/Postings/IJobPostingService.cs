namespace JobTrail.Application.Postings;

/// <summary>Job postings. Postings are created together with applications for now; capture and the worker follow later.</summary>
public interface IJobPostingService
{
    Task<JobPostingResponse> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<JobPostingResponse> UpdateAsync(Guid id, JobPostingInput input, CancellationToken cancellationToken);

    Task<JobPostingResponse> AddSightingAsync(Guid id, SightingInput input, CancellationToken cancellationToken);
}
