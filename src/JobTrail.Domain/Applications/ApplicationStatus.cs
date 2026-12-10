namespace JobTrail.Domain.Applications;

public enum ApplicationStatus
{
    Preparing = 0,
    Applied = 1,
    Interview = 2,
    Offer = 3,
    Rejected = 4,
    Withdrawn = 5,
}

/// <summary>
/// Allowed status changes: preparing → applied → interview → offer, and from any open status to rejected or withdrawn
/// (a declined offer is "withdrawn"). Rejected and withdrawn are final; staying in the same status is always allowed.
/// </summary>
public static class ApplicationStatusWorkflow
{
    private static readonly Dictionary<ApplicationStatus, ApplicationStatus[]> Allowed = new()
    {
        [ApplicationStatus.Preparing] = [ApplicationStatus.Applied, ApplicationStatus.Withdrawn],
        [ApplicationStatus.Applied] = [ApplicationStatus.Interview, ApplicationStatus.Offer, ApplicationStatus.Rejected, ApplicationStatus.Withdrawn],
        [ApplicationStatus.Interview] = [ApplicationStatus.Offer, ApplicationStatus.Rejected, ApplicationStatus.Withdrawn],
        [ApplicationStatus.Offer] = [ApplicationStatus.Rejected, ApplicationStatus.Withdrawn],
        [ApplicationStatus.Rejected] = [],
        [ApplicationStatus.Withdrawn] = [],
    };

    public static bool CanChange(ApplicationStatus from, ApplicationStatus to) => from == to || Allowed[from].Contains(to);

    /// <summary>Statuses reachable from <paramref name="from"/>, for offering choices in the UI.</summary>
    public static IReadOnlyList<ApplicationStatus> NextStatuses(ApplicationStatus from) => Allowed[from];
}
