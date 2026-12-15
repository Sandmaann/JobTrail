using System.Text;
using System.Text.Json;
using JobTrail.Domain.Postings;

namespace JobTrail.Application.Salary;

/// <summary>Instructions and JSON schema for the salary estimate of a posting. The only place to change the prompt.</summary>
internal static class SalaryEstimatePrompt
{
    public const string Purpose = "salary";

    public const string Instructions = """
        You estimate the yearly gross salary in euros that the given job probably pays, for a full-time position in
        Germany unless the posting says otherwise.

        Search the web for salary information on this kind of role: salary surveys and salary statistics, collective
        agreements (Tarifverträge) that apply to the employer or the industry, and statements of the employer itself.
        Job portals are blocked; do not try to reach their content in other ways. Take into account the role, the
        seniority asked for, the region, the industry and the size of the company. If the posting states a salary or a
        pay grade, use it as the main source.

        Fields:
        - min, max: the likely range in whole euros per year (gross, full time). Keep the range realistic and not
          wider than needed; min must not exceed max.
        - reasoning: two to four short German sentences: what the range is based on and what moves it up or down.
        - sources: the URLs of the pages you used, at most five; an empty list if you used none.
        """;

    public static readonly JsonElement Schema = JsonDocument.Parse("""
        {
          "type": "object",
          "properties": {
            "min": { "type": "integer" },
            "max": { "type": "integer" },
            "reasoning": { "type": "string" },
            "sources": { "type": "array", "items": { "type": "string" } }
          },
          "required": ["min", "max", "reasoning", "sources"],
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
        Line(text, "Salary stated in the posting", posting.Salary);
        if (!string.IsNullOrWhiteSpace(posting.Description))
        {
            text.AppendLine().AppendLine("Posting text:").AppendLine(posting.Description.Trim());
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
