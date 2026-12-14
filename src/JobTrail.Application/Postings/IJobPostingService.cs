using JobTrail.Domain.Postings;

namespace JobTrail.Application.Postings;

/// <summary>Job postings, entered by hand, captured, imported or found by the worker.</summary>
public interface IJobPostingService
{
    /// <summary>Postings of a company, newest first; archived ones only when requested.</summary>
    Task<IReadOnlyList<JobPostingSummary>> ListAsync(Guid companyId, bool includeArchived, CancellationToken cancellationToken);

    /// <summary>Interesting postings without any application, newest first.</summary>
    Task<IReadOnlyList<SavedPostingSummary>> ListSavedAsync(bool includeArchived, CancellationToken cancellationToken);

    Task ArchiveAsync(Guid id, CancellationToken cancellationToken);

    Task RestoreAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// New postings, best score first and unscored last; or, with <paramref name="dismissed"/>, the latest dismissed
    /// postings. Optionally only those found by <paramref name="source"/>. Archived postings are left out.
    /// </summary>
    Task<IReadOnlyList<InboxPosting>> ListInboxAsync(bool dismissed, string? source, CancellationToken cancellationToken);

    Task<InboxCount> CountInboxAsync(CancellationToken cancellationToken);

    Task<JobPostingResponse> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<JobPostingResponse> UpdateAsync(Guid id, JobPostingInput input, CancellationToken cancellationToken);

    /// <summary>Moves the posting in the inbox: new, interesting or dismissed.</summary>
    Task<JobPostingResponse> ChangeStatusAsync(Guid id, PostingStatus status, CancellationToken cancellationToken);

    /// <summary>Assigns the posting and its applications to another company.</summary>
    Task<MovePostingResult> MoveAsync(Guid id, MovePostingInput input, CancellationToken cancellationToken);

    Task<JobPostingResponse> AddSightingAsync(Guid id, SightingInput input, CancellationToken cancellationToken);
}
