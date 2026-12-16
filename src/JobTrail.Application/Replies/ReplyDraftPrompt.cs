using System.Globalization;
using System.Text;
using System.Text.Json;
using JobTrail.Domain.Applications;

namespace JobTrail.Application.Replies;

/// <summary>A contact of the company as shown to the AI: numbered, name and role only.</summary>
internal sealed record ReplyContact(int Number, string Name, string? Role);

/// <summary>An earlier history entry as shown to the AI.</summary>
internal sealed record ReplyHistoryLine(DateOnly OccurredOn, HistoryEntryType Type, HistoryDirection Direction, string? Who, string? Content);

/// <summary>What the reply is written from.</summary>
internal sealed record ReplySource(
    DateOnly Today,
    string Message,
    string? Instructions,
    string? Cv,
    string? Guidance,
    string CompanyName,
    string? PostingTitle,
    ApplicationStatus Status,
    IReadOnlyList<ApplicationStatus> NextStatuses,
    IReadOnlyList<ReplyContact> Contacts,
    IReadOnlyList<ReplyHistoryLine> History);

/// <summary>Instructions and JSON schema for a reply draft. The only place to change the prompt.</summary>
internal static class ReplyDraftPrompt
{
    public const string Purpose = "reply-draft";

    /// <summary>Earlier entries beyond this many (newest kept) are left out.</summary>
    public const int MaxHistoryEntries = 10;

    /// <summary>Content of an earlier entry is cut to this length.</summary>
    public const int MaxHistoryContentLength = 1500;

    public const string Instructions = """
        You help a job applicant answer a message about one of their applications (an email from a company or a
        recruiter, or notes of a call). You get the incoming message, the application with its history so far, the
        company's known contacts, and optionally the applicant's CV, their writing guidance and instructions for this
        reply.

        1. Write a reply in the language of the incoming message (usually German), in the tone of the message and the
           applicant's guidance. Answer what was asked, confirm dates or proposals only as the instructions say; if
           something needs the applicant's decision and the instructions do not cover it, leave a placeholder in
           square brackets, e.g. [Terminvorschlag]. Use only facts from the CV, the history and the instructions; never
           invent facts. Plain text, paragraphs separated by blank lines, from the salutation to the closing formula and
           the applicant's name if known. Give a subject line for an email ("Re: ..." if the message has one), or null.
        2. Suggest how to record the incoming message in the history:
           - type: one of Mail, Call, Interview, Offer, Rejection, Other (Interview for an invitation to an interview,
             Offer for a job offer, Rejection for a rejection; otherwise Mail or Call by the kind of message)
           - receivedOn: the date of the message as yyyy-MM-dd if it shows one, otherwise null
           - contact: the number of the known contact who sent the message, or null if none matches
           - nextStep: the applicant's next step in a few words (e.g. "Interview am 12.01. vorbereiten"), or null
           - nextStepDue: its due date as yyyy-MM-dd, or null
           - status: the new application status if the message changes it, chosen from the allowed next statuses only,
             otherwise null
        """;

    public static readonly JsonElement Schema = JsonDocument.Parse("""
        {
          "type": "object",
          "properties": {
            "subject": { "type": ["string", "null"] },
            "body": { "type": "string" },
            "type": { "type": "string" },
            "receivedOn": { "type": ["string", "null"] },
            "contact": { "type": ["integer", "null"] },
            "nextStep": { "type": ["string", "null"] },
            "nextStepDue": { "type": ["string", "null"] },
            "status": { "type": ["string", "null"] }
          },
          "required": ["subject", "body", "type", "receivedOn", "contact", "nextStep", "nextStepDue", "status"],
          "additionalProperties": false
        }
        """).RootElement;

    public static string BuildInput(ReplySource source)
    {
        var text = new StringBuilder();
        text.Append("Today: ").AppendLine(Date(source.Today)).AppendLine();
        Section(text, "Instructions for this reply", source.Instructions);
        Section(text, "Applicant's guidance", source.Guidance);
        Section(text, "Applicant's CV", source.Cv);

        text.AppendLine("## Application");
        text.Append("Company: ").AppendLine(source.CompanyName);
        text.Append("Position: ").AppendLine(source.PostingTitle ?? "none (unsolicited application)");
        text.Append("Status: ").AppendLine(source.Status.ToString());
        text.Append("Allowed next statuses: ")
            .AppendLine(source.NextStatuses.Count == 0 ? "none" : string.Join(", ", source.NextStatuses))
            .AppendLine();

        text.AppendLine("## Known contacts");
        if (source.Contacts.Count == 0)
        {
            text.AppendLine("None.");
        }

        foreach (var contact in source.Contacts)
        {
            text.Append(contact.Number.ToString(CultureInfo.InvariantCulture)).Append(": ").Append(contact.Name);
            if (!string.IsNullOrWhiteSpace(contact.Role))
            {
                text.Append(" (").Append(contact.Role.Trim()).Append(')');
            }

            text.AppendLine();
        }

        text.AppendLine().AppendLine("## History so far (oldest first)");
        if (source.History.Count == 0)
        {
            text.AppendLine("None.");
        }

        foreach (var line in source.History)
        {
            text.Append("- ").Append(Date(line.OccurredOn)).Append(' ').Append(line.Type).Append(", ").Append(line.Direction);
            if (!string.IsNullOrWhiteSpace(line.Who))
            {
                text.Append(", ").Append(line.Who.Trim());
            }

            if (!string.IsNullOrWhiteSpace(line.Content))
            {
                var content = line.Content.Trim();
                if (content.Length > MaxHistoryContentLength)
                {
                    content = content[..MaxHistoryContentLength] + " [cut]";
                }

                text.Append(": ").Append(content.ReplaceLineEndings(" / "));
            }

            text.AppendLine();
        }

        text.AppendLine().AppendLine("## Incoming message").AppendLine(source.Message.Trim());
        return text.ToString().TrimEnd();
    }

    private static string Date(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static void Section(StringBuilder text, string title, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            text.Append("## ").AppendLine(title).AppendLine(value.Trim()).AppendLine();
        }
    }
}
