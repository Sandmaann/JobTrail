using System.Globalization;
using System.Text.Json;
using JobTrail.Application.Ai;
using JobTrail.Application.Common;
using JobTrail.Application.Persistence;
using JobTrail.Domain.Applications;
using JobTrail.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace JobTrail.Application.Replies;

/// <summary>An incoming message (mail text or call notes) and optional instructions for the reply.</summary>
public sealed record ReplyDraftInput(string Message, string? Instructions);

/// <summary>
/// How the AI suggests recording the incoming message; every field is only a suggestion for the user to confirm.
/// <c>ContactId</c> is always a contact of the application's company and <c>Status</c> always an allowed change.
/// </summary>
public sealed record ReplySuggestions(
    HistoryEntryType Type,
    DateOnly? ReceivedOn,
    Guid? ContactId,
    string? NextStep,
    DateOnly? NextStepDue,
    ApplicationStatus? Status);

/// <summary>A reply drafted by the AI; nothing of it is stored.</summary>
public sealed record ReplyDraftResponse(string? Subject, string Body, ReplySuggestions Suggestions);

/// <summary>Drafts replies to incoming messages of an application.</summary>
public interface IReplyDraftService
{
    /// <summary>Drafts a reply and suggestions for the history; stores nothing but the AI log entry.</summary>
    /// <exception cref="NotFoundException">The application does not exist.</exception>
    /// <exception cref="DomainException">The message is empty or a text is too long.</exception>
    /// <exception cref="AiException">AI is off, the call failed, or the answer was unusable.</exception>
    Task<ReplyDraftResponse> DraftAsync(Guid applicationId, ReplyDraftInput input, CancellationToken cancellationToken);
}

internal sealed class ReplyDraftService(IJobTrailDbContext db, IAiClient ai, TimeProvider time) : IReplyDraftService
{
    public const int MaxMessageLength = 20000;

    public const int MaxInstructionsLength = 2000;

    public const int MaxBodyLength = 20000;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<ReplyDraftResponse> DraftAsync(Guid applicationId, ReplyDraftInput input, CancellationToken cancellationToken)
    {
        var message = string.IsNullOrWhiteSpace(input.Message)
            ? throw new DomainException(DomainErrorCodes.Required, "Message is required.")
            : input.Message.Trim();
        if (message.Length > MaxMessageLength)
        {
            throw new DomainException(DomainErrorCodes.OutOfRange, $"The message must be at most {MaxMessageLength} characters.");
        }

        if (input.Instructions is { Length: > MaxInstructionsLength })
        {
            throw new DomainException(
                DomainErrorCodes.OutOfRange, $"Instructions must be at most {MaxInstructionsLength} characters.");
        }

        var application = await db.Applications.IncludeArchived().FirstOrDefaultAsync(a => a.Id == applicationId, cancellationToken)
            ?? throw new NotFoundException("Application");
        var company = await db.Companies.IncludeArchived().FirstAsync(c => c.Id == application.CompanyId, cancellationToken);
        var postingTitle = application.JobPostingId is { } postingId
            ? await db.JobPostings.IncludeArchived().Where(p => p.Id == postingId).Select(p => p.Title).FirstOrDefaultAsync(cancellationToken)
            : null;
        var profile = await db.CoverLetterProfiles.FirstOrDefaultAsync(cancellationToken);

        var contacts = await db.Contacts
            .Where(c => c.CompanyId == company.Id)
            .OrderBy(c => c.Name)
            .Select(c => new { c.Id, c.Name, c.Role })
            .ToListAsync(cancellationToken);
        var allContactNames = await db.Contacts.IncludeArchived()
            .Where(c => c.CompanyId == company.Id)
            .ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);

        var history = application.History
            .OrderBy(e => e.OccurredOn)
            .TakeLast(ReplyDraftPrompt.MaxHistoryEntries)
            .Select(e => new ReplyHistoryLine(
                e.OccurredOn,
                e.Type,
                e.Direction,
                e.ContactId is { } id && allContactNames.TryGetValue(id, out var name) ? name : e.Participant,
                e.Content))
            .ToList();

        var source = new ReplySource(
            DateOnly.FromDateTime(time.GetLocalNow().DateTime),
            message,
            string.IsNullOrWhiteSpace(input.Instructions) ? null : input.Instructions.Trim(),
            profile?.Cv,
            profile?.Guidance,
            company.Name,
            postingTitle,
            application.Status,
            ApplicationStatusWorkflow.NextStatuses(application.Status),
            contacts.Select((c, i) => new ReplyContact(i + 1, c.Name, c.Role)).ToList(),
            history);

        var result = await ai.GenerateJsonAsync(
            new AiRequest(
                ReplyDraftPrompt.Purpose,
                ReplyDraftPrompt.Instructions,
                ReplyDraftPrompt.BuildInput(source),
                ReplyDraftPrompt.Schema,
                new AiRelatedEntity(nameof(JobApplication), application.Id)),
            cancellationToken);
        return Parse(result.Json, application.Status, contacts.Select(c => c.Id).ToList());
    }

    /// <summary>
    /// Reads the AI answer. A missing, empty or too long body is an invalid response; suggestions that do not fit
    /// (unknown type, contact number or status, a status change that is not allowed, a malformed date) are dropped.
    /// </summary>
    internal static ReplyDraftResponse Parse(JsonElement json, ApplicationStatus current, IReadOnlyList<Guid> contactIds)
    {
        Answer? answer;
        try
        {
            answer = json.Deserialize<Answer>(Json);
        }
        catch (JsonException e)
        {
            throw new AiException(AiErrorCodes.InvalidResponse, "The AI answer does not match the expected structure.", e);
        }

        var body = answer?.Body?.Trim();
        if (answer is null || string.IsNullOrEmpty(body))
        {
            throw new AiException(AiErrorCodes.InvalidResponse, "The AI answer has no reply.");
        }

        if (body.Length > MaxBodyLength)
        {
            throw new AiException(AiErrorCodes.InvalidResponse, "The reply of the AI answer is too long.");
        }

        var type = Enum.TryParse<HistoryEntryType>(answer.Type, ignoreCase: true, out var parsedType)
            && Enum.IsDefined(parsedType)
            && parsedType is not (HistoryEntryType.Application or HistoryEntryType.Note)
                ? parsedType
                : HistoryEntryType.Mail;
        Guid? contactId = answer.Contact is { } number && number >= 1 && number <= contactIds.Count ? contactIds[number - 1] : null;
        ApplicationStatus? status = Enum.TryParse<ApplicationStatus>(answer.Status, ignoreCase: true, out var parsedStatus)
            && Enum.IsDefined(parsedStatus)
            && parsedStatus != current
            && ApplicationStatusWorkflow.CanChange(current, parsedStatus)
                ? parsedStatus
                : null;

        return new ReplyDraftResponse(
            Optional(answer.Subject),
            body,
            new ReplySuggestions(type, Date(answer.ReceivedOn), contactId, Optional(answer.NextStep), Date(answer.NextStepDue), status));
    }

    private static string? Optional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static DateOnly? Date(string? value) =>
        DateOnly.TryParseExact(value?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;

    private sealed record Answer(
        string? Subject,
        string? Body,
        string? Type,
        string? ReceivedOn,
        int? Contact,
        string? NextStep,
        string? NextStepDue,
        string? Status);
}
