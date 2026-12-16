using JobTrail.Domain.Applications;

namespace JobTrail.Application.Applications;

/// <summary>Applications with their history.</summary>
public interface IJobApplicationService
{
    Task<IReadOnlyList<ApplicationSummary>> ListAsync(ApplicationQuery query, CancellationToken cancellationToken);

    /// <summary>Active applications whose next step is overdue or due within the next <paramref name="days"/> days.</summary>
    Task<IReadOnlyList<DueApplication>> DueAsync(int days, CancellationToken cancellationToken);

    /// <summary>Returns the application with posting and history; works for archived applications too.</summary>
    Task<ApplicationResponse> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<ApplicationResponse> CreateAsync(CreateApplicationInput input, CancellationToken cancellationToken);

    Task<ApplicationResponse> UpdateAsync(Guid id, ApplicationInput input, CancellationToken cancellationToken);

    Task<ApplicationResponse> ChangeStatusAsync(Guid id, ApplicationStatus status, CancellationToken cancellationToken);

    Task ArchiveAsync(Guid id, CancellationToken cancellationToken);

    Task RestoreAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Deletes a wrongly created application together with its history. The posting is kept.</summary>
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Adds a history entry; a next step on the entry becomes the application's current next step.</summary>
    Task<ApplicationResponse> AddHistoryEntryAsync(Guid id, HistoryEntryInput input, CancellationToken cancellationToken);

    Task<ApplicationResponse> UpdateHistoryEntryAsync(Guid id, Guid entryId, HistoryEntryInput input, CancellationToken cancellationToken);

    Task<ApplicationResponse> DeleteHistoryEntryAsync(Guid id, Guid entryId, CancellationToken cancellationToken);

    /// <summary>
    /// Records a completed reply in one step: an entry for the incoming message (direction incoming), an entry for the
    /// reply (direction outgoing, linked to the incoming entry if both are created) and a status change; each is optional,
    /// but at least one is needed. Nothing is saved if any part fails.
    /// </summary>
    Task<ApplicationResponse> CompleteReplyAsync(Guid id, CompleteReplyInput input, CancellationToken cancellationToken);
}
