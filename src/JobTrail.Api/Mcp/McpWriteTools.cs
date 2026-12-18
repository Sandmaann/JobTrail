using System.ComponentModel;
using JobTrail.Application.Applications;
using JobTrail.Application.Capture;
using JobTrail.Application.Postings;
using JobTrail.Domain.Applications;
using JobTrail.Domain.Postings;
using ModelContextProtocol.Server;

namespace JobTrail.Api.Mcp;

/// <summary>
/// Writing MCP tools. They use the same application services as the app, so validation and the activity log apply.
/// </summary>
[McpServerToolType]
public sealed class McpWriteTools
{
    /// <summary>Source of sightings captured through MCP.</summary>
    public const string CaptureSource = "MCP";

    [McpServerTool(Name = McpToolNames.AddHistoryEntry, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Adds an entry to the history of an application, e.g. a sent mail, a call or an interview. A next step on the entry becomes the application's next step.")]
    public static async Task<ApplicationResponse> AddHistoryEntryAsync(
        IJobApplicationService applications,
        TimeProvider time,
        [Description("Id of the application.")] Guid applicationId,
        [Description("Kind of entry: Application, Mail, Call, Interview, Offer, Rejection, Note, Other.")] HistoryEntryType type,
        [Description("Incoming (from the company), Outgoing (from the user) or Internal (a note).")] HistoryDirection direction,
        [Description("Date of the event as YYYY-MM-DD; today when empty.")] DateOnly? occurredOn = null,
        [Description("What happened or what was written, in short.")] string? content = null,
        [Description("Name of the person at the company, if no contact is linked.")] string? participant = null,
        [Description("Id of a contact of the company.")] Guid? contactId = null,
        [Description("The next step, e.g. \"Rückmeldung abwarten\".")] string? nextStep = null,
        [Description("Due date of the next step as YYYY-MM-DD.")] DateOnly? nextStepDue = null,
        CancellationToken cancellationToken = default)
    {
        var today = DateOnly.FromDateTime(time.GetLocalNow().DateTime);
        var input = new HistoryEntryInput(
            occurredOn ?? today, type, direction, contactId, participant, content, NextStep: nextStep, NextStepDue: nextStepDue);
        return McpReadTools.Compact(await applications.AddHistoryEntryAsync(applicationId, input, cancellationToken));
    }

    [McpServerTool(Name = McpToolNames.ChangeApplicationStatus, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Changes the status of an application. Allowed next statuses are listed in nextStatuses of get_application.")]
    public static async Task<ApplicationResponse> ChangeApplicationStatusAsync(
        IJobApplicationService applications,
        [Description("Id of the application.")] Guid applicationId,
        [Description("New status: Preparing, Applied, Interview (first interview), TechnicalInterview, FurtherInterview (any later round), Offer, Rejected, Withdrawn.")] ApplicationStatus status,
        CancellationToken cancellationToken = default) =>
        McpReadTools.Compact(await applications.ChangeStatusAsync(applicationId, status, cancellationToken));

    [McpServerTool(Name = McpToolNames.ChangePostingStatus, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Sorts a posting: Interesting keeps it, Dismissed removes it from the inbox, New puts it back into the inbox.")]
    public static async Task<JobPostingResponse> ChangePostingStatusAsync(
        IJobPostingService postings,
        [Description("Id of the posting.")] Guid postingId,
        [Description("New status: New, Interesting or Dismissed.")] PostingStatus status,
        CancellationToken cancellationToken = default) =>
        McpReadTools.Compact(await postings.ChangeStatusAsync(postingId, status, cancellationToken));

    [McpServerTool(Name = McpToolNames.CapturePosting, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Saves a job posting as interesting, like capturing it in the app. The company is matched by name (or created) and a posting with the same link or title is reused. Fill in the fields from the posting yourself; JobTrail does not fetch the link.")]
    public static Task<CaptureResult> CapturePostingAsync(
        ICaptureService capture,
        [Description("Name of the employer.")] string companyName,
        [Description("Job title.")] string title,
        [Description("Place of work.")] string? location = null,
        [Description("Remote work as stated, e.g. \"2 Tage Homeoffice\".")] string? remote = null,
        [Description("Salary as stated in the posting.")] string? salary = null,
        [Description("Full posting text as plain text.")] string? description = null,
        [Description("Link to the posting.")] string? url = null,
        CancellationToken cancellationToken = default) =>
        capture.SaveAsync(
            new CaptureRequest(companyName, title, location, remote, salary, description, CaptureSource, url), cancellationToken);
}
