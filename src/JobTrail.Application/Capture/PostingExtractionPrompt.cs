using System.Text.Json;

namespace JobTrail.Application.Capture;

/// <summary>Instructions and JSON schema for extracting a posting. Provider-independent; the only place to change the prompt.</summary>
internal static class PostingExtractionPrompt
{
    public const string Purpose = "capture";

    /// <summary>Longer input is cut; a career page rarely needs more and it keeps cost and latency low.</summary>
    public const int MaxInputCharacters = 60_000;

    public const string TruncationNote = "[The text was cut here because it is too long.]";

    public const string Instructions = """
        You extract a job posting from text the user copied from a web page or pasted by hand.
        The text is usually German, sometimes English. It may contain page navigation, cookie notices or
        unrelated content around the posting; ignore all of that.

        Rules:
        - Set isJobPosting to false if the text contains no job posting; then the other fields may be null.
        - company: the hiring company. If a recruitment agency advertises for an unnamed client, use the agency.
        - title: the job title as advertised, without gender suffixes like "(m/w/d)".
        - location: city or region as advertised; null if none.
        - remote: the remote or hybrid rule as advertised in a few words (e.g. "100 % remote", "hybrid, 2 days office"); null if not mentioned.
        - salary: as advertised, in a few words (e.g. "60.000–70.000 € p.a."); null if not mentioned. Never estimate.
        - description: the full posting text cleaned of page clutter, in its original language and wording.
          Keep headings and lists as plain text with line breaks. Do not summarize or translate.
        - contact: the named contact person for applicants, or null. Only use data that appears in the text.
        - source: where the posting was published if the text or URL shows it (e.g. "LinkedIn", "StepStone",
          "Company website"); null if unknown.
        Never invent data. Use null for anything the text does not state.
        """;

    public static readonly JsonElement Schema = JsonDocument.Parse("""
        {
          "type": "object",
          "properties": {
            "isJobPosting": { "type": "boolean" },
            "company": { "type": ["string", "null"] },
            "title": { "type": ["string", "null"] },
            "location": { "type": ["string", "null"] },
            "remote": { "type": ["string", "null"] },
            "salary": { "type": ["string", "null"] },
            "description": { "type": ["string", "null"] },
            "contact": {
              "anyOf": [
                { "type": "null" },
                {
                  "type": "object",
                  "properties": {
                    "name": { "type": "string" },
                    "role": { "type": ["string", "null"] },
                    "email": { "type": ["string", "null"] },
                    "phone": { "type": ["string", "null"] }
                  },
                  "required": ["name", "role", "email", "phone"],
                  "additionalProperties": false
                }
              ]
            },
            "source": { "type": ["string", "null"] }
          },
          "required": ["isJobPosting", "company", "title", "location", "remote", "salary", "description", "contact", "source"],
          "additionalProperties": false
        }
        """).RootElement;

    /// <summary>The user message: URL and page title (if known) followed by the posting text, cut to the limit.</summary>
    public static (string Input, bool Truncated) BuildInput(PostingSource source)
    {
        var text = source.Text.Trim();
        var truncated = text.Length > MaxInputCharacters;
        if (truncated)
        {
            text = text[..MaxInputCharacters] + "\n" + TruncationNote;
        }

        var header = new List<string>();
        if (!string.IsNullOrWhiteSpace(source.Url))
        {
            header.Add($"URL: {source.Url.Trim()}");
        }

        if (!string.IsNullOrWhiteSpace(source.PageTitle))
        {
            header.Add($"Page title: {source.PageTitle.Trim()}");
        }

        var input = header.Count == 0 ? text : $"{string.Join("\n", header)}\n\n{text}";
        return (input, truncated);
    }
}
