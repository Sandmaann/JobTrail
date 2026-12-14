using System.Text;
using System.Text.Json;
using JobTrail.Domain.Postings;

namespace JobTrail.Application.Research;

/// <summary>Instructions and JSON schema for the web research of a posting. The only place to change the prompt.</summary>
internal static class PostingResearchPrompt
{
    public const string Purpose = "research";

    public const string Instructions = """
        You check a job posting that came from a job alert mail or a job search API. These deliver only part of a
        posting, and some portals send postings that only loosely match.

        Search the web for the original posting, preferably on the employer's own careers page or its applicant
        tracking system. Job portals are blocked; do not try to reach their content in other ways.

        Decide on one state:
        - found: a page shows the same job at the same company (same or clearly the same role, same place). Read the
          page and take the full posting text as plain text. Keep its structure with line breaks and "- " for list
          items. Do not shorten, translate or summarize it.
        - not_found: no original was found, and the given information fits together (title, company and place are
          plausible, the short text matches the title).
        - contradictory: the given information does not fit together (e.g. the short text describes another job), or
          the page found clearly contradicts it (other place, other role).

        Fields:
        - url: the page of the original posting when found, otherwise null.
        - description: the full posting text when found, otherwise null.
        - remote, salary: as stated on the page found (e.g. "2 Tage Homeoffice", "55.000–65.000 € im Jahr"), null if
          not stated or not found.
        - note: one or two short German sentences on what you found or what does not fit. Mention it when the
          posting is no longer online.
        """;

    public static readonly JsonElement Schema = JsonDocument.Parse("""
        {
          "type": "object",
          "properties": {
            "state": { "type": "string", "enum": ["found", "not_found", "contradictory"] },
            "url": { "type": ["string", "null"] },
            "description": { "type": ["string", "null"] },
            "remote": { "type": ["string", "null"] },
            "salary": { "type": ["string", "null"] },
            "note": { "type": "string" }
          },
          "required": ["state", "url", "description", "remote", "salary", "note"],
          "additionalProperties": false
        }
        """).RootElement;

    public static string BuildInput(JobPosting posting, string companyName)
    {
        var text = new StringBuilder();
        Line(text, "Title", posting.Title);
        Line(text, "Company", companyName);
        Line(text, "Place", posting.Location);
        Line(text, "Remote", posting.Remote);
        Line(text, "Salary", posting.Salary);
        foreach (var sighting in posting.Sightings)
        {
            Line(text, "Found at", sighting.Url is null ? sighting.Source : $"{sighting.Source}: {sighting.Url}");
        }

        if (!string.IsNullOrWhiteSpace(posting.Description))
        {
            text.AppendLine().AppendLine("Short text from the source:").AppendLine(posting.Description.Trim());
        }

        return text.ToString().TrimEnd();
    }

    private static void Line(StringBuilder text, string label, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            text.Append(label).Append(": ").AppendLine(value.Trim());
        }
    }
}
