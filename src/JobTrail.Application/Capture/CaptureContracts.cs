namespace JobTrail.Application.Capture;

/// <summary>What the user captured: the posting text, and where it came from if known.</summary>
public sealed record PostingSource(string Text, string? Url = null, string? PageTitle = null);

/// <summary>A contact person named in the posting.</summary>
public sealed record ContactSuggestion(string Name, string? Role, string? Email, string? Phone);

/// <summary>
/// The structured posting the AI suggests; the user reviews it before saving. <c>Source</c> is where the posting
/// was published (e.g. "LinkedIn"), <c>Url</c> the captured link, <c>InputTruncated</c> tells that only the beginning
/// of a long text was sent, <c>AiLogId</c> points to the AI log entry.
/// </summary>
public sealed record PostingSuggestion(
    string Company,
    string Title,
    string? Location,
    string? Remote,
    string? Salary,
    string? Description,
    ContactSuggestion? Contact,
    string? Source,
    string? Url,
    bool InputTruncated,
    Guid AiLogId);

/// <summary>Stable error codes of capture.</summary>
public static class CaptureErrorCodes
{
    /// <summary>The text does not contain a job posting with at least title and company.</summary>
    public const string NotAPosting = "capture_not_a_posting";
}
