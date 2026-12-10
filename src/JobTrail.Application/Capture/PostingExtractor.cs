using System.Text.Json;
using System.Text.Json.Serialization;
using JobTrail.Application.Ai;
using JobTrail.Application.Common;
using JobTrail.Domain.Common;

namespace JobTrail.Application.Capture;

/// <summary>Turns captured posting text into a structured suggestion using AI.</summary>
public interface IPostingExtractor
{
    /// <exception cref="DomainException">The text is empty or the URL is not an http(s) URL.</exception>
    /// <exception cref="UnprocessableException">The text contains no posting with title and company.</exception>
    /// <exception cref="AiException">AI is off or the AI call failed.</exception>
    Task<PostingSuggestion> ExtractAsync(PostingSource source, CancellationToken cancellationToken);
}

internal sealed class PostingExtractor(IAiClient ai) : IPostingExtractor
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<PostingSuggestion> ExtractAsync(PostingSource source, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(source.Text))
        {
            throw new DomainException(DomainErrorCodes.Required, "Posting text is required.");
        }

        var url = ValidateUrl(source.Url);
        var (input, truncated) = PostingExtractionPrompt.BuildInput(source with { Url = url });
        var result = await ai.GenerateJsonAsync(
            new AiRequest(PostingExtractionPrompt.Purpose, PostingExtractionPrompt.Instructions, input, PostingExtractionPrompt.Schema),
            cancellationToken);

        Extraction? extraction;
        try
        {
            extraction = result.Json.Deserialize<Extraction>(Json);
        }
        catch (JsonException e)
        {
            throw new AiException(AiErrorCodes.InvalidResponse, "The AI answer does not match the expected structure.", e);
        }

        if (extraction is not { IsJobPosting: true } || Clean(extraction.Company) is not { } company || Clean(extraction.Title) is not { } title)
        {
            throw new UnprocessableException(CaptureErrorCodes.NotAPosting, "No job posting with title and company was found in the text.");
        }

        var contact = extraction.Contact is { } c && Clean(c.Name) is { } name
            ? new ContactSuggestion(name, Clean(c.Role), Clean(c.Email), Clean(c.Phone))
            : null;
        return new PostingSuggestion(
            company,
            title,
            Clean(extraction.Location),
            Clean(extraction.Remote),
            Clean(extraction.Salary),
            Clean(extraction.Description),
            contact,
            Clean(extraction.Source),
            url,
            truncated,
            result.LogId);
    }

    /// <summary>Same rule as the domain: only absolute http and https URLs.</summary>
    private static string? ValidateUrl(string? url)
    {
        var trimmed = Clean(url);
        if (trimmed is null)
        {
            return null;
        }

        return Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            ? trimmed
            : throw new DomainException(DomainErrorCodes.InvalidUrl, "URL must be an http or https URL.");
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private sealed record Extraction(
        [property: JsonRequired] bool IsJobPosting,
        string? Company,
        string? Title,
        string? Location,
        string? Remote,
        string? Salary,
        string? Description,
        ExtractedContact? Contact,
        string? Source);

    private sealed record ExtractedContact(string? Name, string? Role, string? Email, string? Phone);
}
