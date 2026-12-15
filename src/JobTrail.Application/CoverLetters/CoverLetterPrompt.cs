using System.Text;
using System.Text.Json;

namespace JobTrail.Application.CoverLetters;

/// <summary>What the cover letter is written from.</summary>
internal sealed record CoverLetterSource(
    string? Profile,
    string Cv,
    string? Guidance,
    string? SampleLetter,
    string CompanyName,
    string? CompanyLocation,
    string? CompanyWebsite,
    string? PostingTitle,
    string? PostingLocation,
    string? PostingDescription,
    string? Instructions);

/// <summary>Instructions and JSON schema for a cover letter draft. The only place to change the prompt.</summary>
internal static class CoverLetterPrompt
{
    public const string Purpose = "cover-letter";

    public const string Instructions = """
        You write a cover letter (Anschreiben) in German for a job application of the applicant described below.

        Use only facts from the applicant's CV and profile; never invent experience, degrees, skills or numbers. Relate
        the applicant's experience to what the posting asks for, with concrete examples from the CV. If there is no
        posting, it is an unsolicited application to the company: say why this company and which kind of role.

        Follow the applicant's guidance (salutation, length, tone, what to mention or avoid). If a sample letter is
        given, follow its style and structure, but do not copy its content. Instructions for this letter take
        precedence over the guidance.

        Write the letter body as plain text with paragraphs separated by blank lines: from the salutation to the
        closing formula and the applicant's name. No address block, no date, no subject line, no Markdown.
        """;

    public static readonly JsonElement Schema = JsonDocument.Parse("""
        {
          "type": "object",
          "properties": { "letter": { "type": "string" } },
          "required": ["letter"],
          "additionalProperties": false
        }
        """).RootElement;

    public static string BuildInput(CoverLetterSource source)
    {
        var text = new StringBuilder();
        Section(text, "Instructions for this letter", source.Instructions);
        Section(text, "Applicant's guidance", source.Guidance);
        Section(text, "Applicant's profile", source.Profile);
        Section(text, "Applicant's CV", source.Cv);
        Section(text, "Sample letter", source.SampleLetter);

        text.AppendLine("## Company");
        Line(text, "Name", source.CompanyName);
        Line(text, "Place", source.CompanyLocation);
        Line(text, "Website", source.CompanyWebsite);
        text.AppendLine();

        if (source.PostingTitle is null)
        {
            text.AppendLine("## Posting").AppendLine("None: unsolicited application.");
        }
        else
        {
            text.AppendLine("## Posting");
            Line(text, "Title", source.PostingTitle);
            Line(text, "Place", source.PostingLocation);
            if (!string.IsNullOrWhiteSpace(source.PostingDescription))
            {
                text.AppendLine().AppendLine(source.PostingDescription.Trim());
            }
        }

        return text.ToString().TrimEnd();
    }

    private static void Section(StringBuilder text, string title, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            text.Append("## ").AppendLine(title).AppendLine(value.Trim()).AppendLine();
        }
    }

    private static void Line(StringBuilder text, string label, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            text.Append(label).Append(": ").AppendLine(value.Trim());
        }
    }
}
