namespace JobTrail.Domain.Applications;

/// <summary>
/// Status of an application. <see cref="Interview"/> is the first interview; <see cref="TechnicalInterview"/> and
/// <see cref="FurtherInterview"/> (any later round, e.g. on site) follow it. New values are appended, the status is
/// stored as text.
/// </summary>
public enum ApplicationStatus
{
    Preparing = 0,
    Applied = 1,
    Interview = 2,
    Offer = 3,
    Rejected = 4,
    Withdrawn = 5,
    TechnicalInterview = 6,
    FurtherInterview = 7,
}

/// <summary>
/// Allowed status changes: preparing → applied → interview → technical interview → further interview → offer, where
/// interview stages may be skipped and every stage may go straight to offer; from any open status to rejected or
/// withdrawn (a declined offer is "withdrawn"). Rejected and withdrawn are final; staying in the same status is always
/// allowed.
/// </summary>
public static class ApplicationStatusWorkflow
{
    private static readonly Dictionary<ApplicationStatus, ApplicationStatus[]> Allowed = new()
    {
        [ApplicationStatus.Preparing] = [ApplicationStatus.Applied, ApplicationStatus.Withdrawn],
        [ApplicationStatus.Applied] =
        [
            ApplicationStatus.Interview, ApplicationStatus.TechnicalInterview, ApplicationStatus.FurtherInterview,
            ApplicationStatus.Offer, ApplicationStatus.Rejected, ApplicationStatus.Withdrawn,
        ],
        [ApplicationStatus.Interview] =
        [
            ApplicationStatus.TechnicalInterview, ApplicationStatus.FurtherInterview,
            ApplicationStatus.Offer, ApplicationStatus.Rejected, ApplicationStatus.Withdrawn,
        ],
        [ApplicationStatus.TechnicalInterview] =
        [
            ApplicationStatus.FurtherInterview, ApplicationStatus.Offer, ApplicationStatus.Rejected, ApplicationStatus.Withdrawn,
        ],
        [ApplicationStatus.FurtherInterview] = [ApplicationStatus.Offer, ApplicationStatus.Rejected, ApplicationStatus.Withdrawn],
        [ApplicationStatus.Offer] = [ApplicationStatus.Rejected, ApplicationStatus.Withdrawn],
        [ApplicationStatus.Rejected] = [],
        [ApplicationStatus.Withdrawn] = [],
    };

    public static bool CanChange(ApplicationStatus from, ApplicationStatus to) => from == to || Allowed[from].Contains(to);

    /// <summary>Statuses reachable from <paramref name="from"/>, for offering choices in the UI.</summary>
    public static IReadOnlyList<ApplicationStatus> NextStatuses(ApplicationStatus from) => Allowed[from];
}
