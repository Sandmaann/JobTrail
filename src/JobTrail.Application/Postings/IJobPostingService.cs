namespace JobTrail.Application.Postings;

/// <summary>Job postings. Postings are created together with applications for now; capture and the worker follow later.</summary>
public interface IJobPostingService
{
    /// <summary>Postings of a company, newest first; archived ones only when requested.</summary>
    Task<IReadOnlyList<JobPostingSummary>> ListAsync(Guid companyId, bool includeArchived, CancellationToken cancellationToken);

    /// <summary>Postings without any application, newest first.</summary>
    Task<IReadOnlyList<SavedPostingSummary>> ListSavedAsync(bool includeArchived, CancellationToken cancellationToken);

    Task ArchiveAsync(Guid id, CancellationToken cancellationToken);

    Task RestoreAsync(Guid id, CancellationToken cancellationToken);

    Task<JobPostingResponse> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<JobPostingResponse> UpdateAsync(Guid id, JobPostingInput input, CancellationToken cancellationToken);

    Task<JobPostingResponse> AddSightingAsync(Guid id, SightingInput input, CancellationToken cancellationToken);
}
