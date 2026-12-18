using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Unicode;
using JobTrail.Application.Activity;
using JobTrail.Application.Ai;
using JobTrail.Application.Capture;
using JobTrail.Application.Persistence;
using JobTrail.Application.Places;
using JobTrail.Application.Sources;
using JobTrail.Domain.Activity;
using Microsoft.EntityFrameworkCore;

namespace JobTrail.Application.Mail;

/// <summary>
/// Reads the postings of an alert mail with AI and hands them to the job source intake: known postings are skipped,
/// the same job becomes a sighting, the filters of the search profile apply, the rest lands in the inbox.
/// </summary>
internal sealed class AlertMailProcessor(IJobTrailDbContext db, IAiClient ai, IPostingIntake intake, PlaceService places, ActivityScope activity)
    : IAlertMailProcessor
{
    public const string SourcePrefix = "E-Mail";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Raw data stays readable: umlauts and the like are not escaped.</summary>
    private static readonly JsonSerializerOptions RawJson = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
    };

    public async Task<AlertMailResult> ProcessAsync(MailContent mail, CancellationToken cancellationToken)
    {
        var result = await ai.GenerateJsonAsync(
            new AiRequest(AlertMailPrompt.Purpose, AlertMailPrompt.Instructions, AlertMailPrompt.BuildInput(mail), AlertMailPrompt.Schema,
                MaxOutputTokens: 8000),
            cancellationToken);
        var extraction = Parse(result.Json);
        var postings = ToPostings(extraction, mail);
        if (!extraction.IsJobAlert || postings.Count == 0)
        {
            return new AlertMailResult(false, 0, 0);
        }

        var source = SourceName(extraction.Portal);
        var profile = await db.SearchProfiles.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        var added = 0;
        foreach (var posting in postings)
        {
            if (await intake.IsKnownAsync(source, posting, cancellationToken))
            {
                continue;
            }

            var filter = profile is null ? null : PostingFilters.Check(places.WithDistance(posting, profile), profile);
            if (await intake.AddAsync(source, posting, filter, cancellationToken) == IntakeResult.NewPosting)
            {
                added++;
            }
        }

        using (activity.Begin(ActivityAction.Fetched))
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        return new AlertMailResult(true, postings.Count, added);
    }

    /// <summary>"E-Mail: StepStone", or "E-Mail" when the portal is unknown.</summary>
    internal static string SourceName(string? portal)
    {
        var name = portal?.Trim();
        return string.IsNullOrEmpty(name) ? SourcePrefix : $"{SourcePrefix}: {(name.Length > 40 ? name[..40] : name)}";
    }

    internal static Extraction Parse(JsonElement json)
    {
        try
        {
            return json.Deserialize<Extraction>(Json)
                ?? throw new AiException(AiErrorCodes.InvalidResponse, "The AI answer is empty.");
        }
        catch (JsonException e)
        {
            throw new AiException(AiErrorCodes.InvalidResponse, "The AI answer does not match the expected structure.", e);
        }
    }

    /// <summary>
    /// Postings with title and company. The external id is the link without tracking parameters, or a
    /// hash of title, company and place when there is none, so the same posting from another mail is known.
    /// </summary>
    internal static IReadOnlyList<SourcePosting> ToPostings(Extraction extraction, MailContent mail)
    {
        var result = new List<SourcePosting>();
        foreach (var item in extraction.Postings ?? [])
        {
            if (Clean(item.Title) is not { } title || Clean(item.Company) is not { } company)
            {
                continue;
            }

            var location = Clean(item.Location);
            var link = Clean(item.Url);
            var url = PostingUrl.Normalize(link) is { } normalized ? normalized : null;
            var raw = JsonSerializer.Serialize(new { mail = new { mail.Summary.Subject, mail.Summary.Date }, posting = item }, RawJson);
            result.Add(new SourcePosting(
                url ?? Hash($"{title}\n{company}\n{location}"),
                title,
                company,
                Url: url is null ? null : link,
                Location: location,
                Remote: Clean(item.Remote),
                Description: Clean(item.Snippet),
                RawData: raw,
                NeedsResearch: true));
        }

        return result;
    }

    private static string Hash(string value) => "sha256:" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value.ToLowerInvariant())));

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    internal sealed record Extraction(bool IsJobAlert, string? Portal, IReadOnlyList<ExtractedPosting>? Postings);

    internal sealed record ExtractedPosting(
        [property: JsonPropertyName("title")] string? Title,
        [property: JsonPropertyName("company")] string? Company,
        [property: JsonPropertyName("location")] string? Location,
        [property: JsonPropertyName("url")] string? Url,
        [property: JsonPropertyName("remote")] string? Remote,
        [property: JsonPropertyName("snippet")] string? Snippet);
}
