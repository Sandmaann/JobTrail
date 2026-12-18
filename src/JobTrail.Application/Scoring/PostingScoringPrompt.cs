using System.Text;
using System.Text.Json;
using JobTrail.Domain.Postings;
using JobTrail.Domain.Search;

namespace JobTrail.Application.Scoring;

/// <summary>Instructions and JSON schema for scoring a posting against the search profile. The only place to change the prompt.</summary>
internal static class PostingScoringPrompt
{
    public const string Purpose = "scoring";

    /// <summary>Longer descriptions are cut; the start of a posting holds what matters for the score.</summary>
    public const int MaxDescriptionCharacters = 15_000;

    public const string Instructions = """
        You rate how well a job posting fits a job seeker, based on their search profile.
        The posting and profile are usually German; answer in German.

        Rules:
        - score: an integer from 0 to 100. 90–100 fits very well, 70–89 fits well with small gaps,
          40–69 partly fits, below 40 hardly fits or is a different kind of job.
        - reasoning: two or three short sentences on why the posting fits or not.
        - gaps: what the posting asks for that the profile does not show, or what the profile wants that the
          posting does not offer, as a short list in one line separated by "; ". null if there are none.
        - Place: when the posting is outside the radius of the search profile and not fully remote, the score is at most 39,
          and the gaps name the distance. "Distance" gives the straight-line distance when it is known; without it, judge
          the place names yourself. Hybrid work, some home office days or "remote possible" are not fully remote. A posting
          within the radius, or fully remote, is judged on its content. Without a place in the search profile, skip this rule.
        - Judge only from the given text. Do not invent requirements. A shortened description is not a gap.
        - "Data" says how complete the posting is. With only a short text, judge what is there and do not count missing
          details against the posting; say in the reasoning that the information is incomplete. If the information is
          contradictory, score lower and say why.
        """;

    public static readonly JsonElement Schema = JsonDocument.Parse("""
        {
          "type": "object",
          "properties": {
            "score": { "type": "integer" },
            "reasoning": { "type": "string" },
            "gaps": { "type": ["string", "null"] }
          },
          "required": ["score", "reasoning", "gaps"],
          "additionalProperties": false
        }
        """).RootElement;

    /// <summary>
    /// The input for one posting. <paramref name="distanceKm"/> is the straight-line distance from the search place to the
    /// posting, when both places are known.
    /// </summary>
    public static string BuildInput(SearchProfile profile, JobPosting posting, string companyName, double? distanceKm = null)
    {
        var text = new StringBuilder();
        text.AppendLine("# Search profile");
        Line(text, "Search terms", string.Join(", ", profile.SearchTerms));
        Line(text, "Place", profile.Location is null ? null : profile.RadiusKm is { } radius ? $"{profile.Location} (within {radius} km)" : profile.Location);
        Line(text, "Must mention one of", string.Join(", ", profile.RequiredWords));
        if (!string.IsNullOrWhiteSpace(profile.Profile))
        {
            text.AppendLine().AppendLine(profile.Profile.Trim());
        }

        text.AppendLine().AppendLine("# Job posting");
        Line(text, "Title", posting.Title);
        Line(text, "Company", companyName);
        Line(text, "Place", posting.Location);
        Line(text, "Distance", DistanceLine(profile, distanceKm));
        Line(text, "Remote", posting.Remote);
        Line(text, "Salary", posting.Salary);
        Line(text, "Data", DataLine(posting));
        if (!string.IsNullOrWhiteSpace(posting.Description))
        {
            var description = posting.Description.Trim();
            text.AppendLine().AppendLine(description.Length > MaxDescriptionCharacters
                ? description[..MaxDescriptionCharacters] + "\n[The description was cut here because it is too long.]"
                : description);
        }

        return text.ToString().TrimEnd();
    }

    private static string? DistanceLine(SearchProfile profile, double? distanceKm)
    {
        if (distanceKm is not { } distance)
        {
            return null;
        }

        var km = (int)Math.Round(distance);
        return profile.RadiusKm switch
        {
            null => $"about {km} km from the search place",
            { } radius when distance > radius => $"about {km} km from the search place, outside the radius of {radius} km",
            { } radius => $"about {km} km from the search place, within the radius of {radius} km",
        };
    }

    private static string DataLine(JobPosting posting)
    {
        var state = posting.DataState switch
        {
            PostingDataState.Pending => "only a short text from the source; not researched yet",
            PostingDataState.Found => "full text of the original posting",
            PostingDataState.NotFound => "only a short text from the source; the original was not found",
            PostingDataState.Contradictory => "contradictory information",
            _ => "full text",
        };
        return posting.DataNote is { } note ? $"{state} ({note})" : state;
    }

    private static void Line(StringBuilder text, string label, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            text.Append(label).Append(": ").AppendLine(value.Trim());
        }
    }
}
