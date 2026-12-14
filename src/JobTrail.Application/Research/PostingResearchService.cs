using System.Text.Json;
using JobTrail.Application.Ai;
using JobTrail.Application.Budgets;
using JobTrail.Application.Capture;
using JobTrail.Application.Common;
using JobTrail.Application.Persistence;
using JobTrail.Application.Postings;
using JobTrail.Domain.Budgets;
using JobTrail.Domain.Postings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JobTrail.Application.Research;

/// <summary>Looks for the original of postings on the web, within the daily research limit.</summary>
public interface IPostingResearchService
{
    /// <summary>
    /// Researches pending postings that are not dismissed, newest first, as far as today's limit allows. Does nothing
    /// without AI. Stops at the first failed call; the posting is tried again on the next run. Returns the number of
    /// researched postings.
    /// </summary>
    Task<int> ResearchDueAsync(CancellationToken cancellationToken);

    /// <summary>Researches one posting right away, whatever its data state; counts against today's limit.</summary>
    /// <exception cref="ConflictException">Today's research limit is used up.</exception>
    /// <exception cref="AiException">AI is off, or the call failed.</exception>
    Task<JobPostingResponse> ResearchNowAsync(Guid postingId, CancellationToken cancellationToken);
}

internal sealed partial class PostingResearchService(
    IJobTrailDbContext db,
    IAiClient ai,
    IAiBudgets budgets,
    IOptions<ResearchOptions> options,
    TimeProvider time,
    ILogger<PostingResearchService> logger) : IPostingResearchService
{
    /// <summary>Source of the sighting added for the original posting.</summary>
    public const string SightingSource = "Web-Recherche";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly ResearchOptions _options = options.Value;

    public async Task<int> ResearchDueAsync(CancellationToken cancellationToken)
    {
        if (!ai.GetStatus().Available)
        {
            return 0;
        }

        await budgets.PruneAsync(cancellationToken);
        var day = await budgets.TodayAsync(AiBudgetKind.Research, cancellationToken);
        var remaining = day.Remaining(budgets.DailyLimit(AiBudgetKind.Research));
        if (remaining == 0)
        {
            await db.SaveChangesAsync(cancellationToken);
            return 0;
        }

        var due = await db.JobPostings
            .Where(p => p.DataState == PostingDataState.Pending && p.Status != PostingStatus.Dismissed)
            .OrderByDescending(p => p.CreatedAt)
            .Take(remaining)
            .Join(db.Companies, p => p.CompanyId, c => c.Id, (p, c) => new { Posting = p, Company = c.Name })
            .ToListAsync(cancellationToken);
        var researched = 0;
        foreach (var item in due)
        {
            day.CountCall();
            try
            {
                await ResearchAsync(item.Posting, item.Company, cancellationToken);
                researched++;
            }
            catch (AiException e)
            {
                await db.SaveChangesAsync(cancellationToken);
                LogFailed(e.Code, item.Posting.Id);
                return researched;
            }

            await db.SaveChangesAsync(cancellationToken);
        }

        var left = day.Remaining(budgets.DailyLimit(AiBudgetKind.Research));
        if (researched > 0)
        {
            LogResearched(researched, left);
        }

        return researched;
    }

    public async Task<JobPostingResponse> ResearchNowAsync(Guid postingId, CancellationToken cancellationToken)
    {
        var posting = await db.JobPostings.IncludeArchived().FirstOrDefaultAsync(p => p.Id == postingId, cancellationToken)
            ?? throw new NotFoundException("Job posting");
        var day = await budgets.TodayAsync(AiBudgetKind.Research, cancellationToken);
        if (day.Remaining(budgets.DailyLimit(AiBudgetKind.Research)) == 0)
        {
            throw new ConflictException(ConflictCodes.BudgetExhausted, "Today's research limit is used up.");
        }

        if (!ai.GetStatus().Available)
        {
            throw new AiException(AiErrorCodes.Unavailable, "AI is not configured.");
        }

        var company = await db.Companies.IncludeArchived().Where(c => c.Id == posting.CompanyId).Select(c => c.Name)
            .FirstAsync(cancellationToken);
        day.CountCall();
        try
        {
            await ResearchAsync(posting, company, cancellationToken);
        }
        finally
        {
            // The call is counted even when it failed; it was made and may have cost money.
            await db.SaveChangesAsync(CancellationToken.None);
        }

        return posting.ToResponse();
    }

    private async Task ResearchAsync(JobPosting posting, string company, CancellationToken cancellationToken)
    {
        var result = await ai.GenerateJsonAsync(
            new AiRequest(
                PostingResearchPrompt.Purpose,
                PostingResearchPrompt.Instructions,
                PostingResearchPrompt.BuildInput(posting, company),
                PostingResearchPrompt.Schema,
                new AiRelatedEntity(nameof(JobPosting), posting.Id),
                WebSearch: new AiWebSearch(_options.EffectiveBlockedDomains, _options.MaxSearches)),
            cancellationToken);
        Apply(posting, Parse(result.Json), _options, time.GetUtcNow());
    }

    /// <summary>Reads the AI answer; an unknown state or a wrong structure is an invalid response.</summary>
    internal static ResearchAnswer Parse(JsonElement json)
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

        PostingDataState? state = answer?.State?.Trim().ToLowerInvariant() switch
        {
            "found" => PostingDataState.Found,
            "not_found" => PostingDataState.NotFound,
            "contradictory" => PostingDataState.Contradictory,
            _ => null,
        };
        if (state is not { } known)
        {
            throw new AiException(AiErrorCodes.InvalidResponse, $"Unknown research state '{answer?.State}'.");
        }

        return new ResearchAnswer(known, Clean(answer!.Url), Clean(answer.Description), Clean(answer.Remote), Clean(answer.Salary), Clean(answer.Note));
    }

    /// <summary>
    /// Takes the result into the posting. A found page counts only with a full text and a link that is no job portal;
    /// otherwise the posting keeps the source's information and counts as not found.
    /// </summary>
    internal static void Apply(JobPosting posting, ResearchAnswer answer, ResearchOptions options, DateTimeOffset now)
    {
        if (answer.State != PostingDataState.Found)
        {
            posting.RecordResearch(answer.State, answer.Note, now);
            return;
        }

        if (answer.Description is not { } description
            || PostingUrl.Normalize(answer.Url) is null
            || !Uri.TryCreate(answer.Url, UriKind.Absolute, out var url)
            || options.IsBlocked(url))
        {
            posting.RecordResearch(
                PostingDataState.NotFound, string.Join(" ", answer.Note, "Die gefundene Seite war nicht verwendbar."), now);
            return;
        }

        var details = posting.Details;
        posting.UpdateDetails(details with
        {
            Description = description,
            Remote = details.Remote ?? answer.Remote,
            Salary = details.Salary ?? answer.Salary,
        });
        if (!posting.Sightings.Any(s => PostingUrl.SameAs(s.Url, answer.Url)))
        {
            posting.AddSighting(SightingSource, answer.Url, now);
        }

        posting.RecordResearch(PostingDataState.Found, answer.Note, now);
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private sealed record Answer(string? State, string? Url, string? Description, string? Remote, string? Salary, string? Note);

    [LoggerMessage(Level = LogLevel.Information, Message = "Researched {Count} postings, {Remaining} researches left today")]
    private partial void LogResearched(int count, int remaining);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Research of posting {PostingId} failed ({Code}); trying again on the next run")]
    private partial void LogFailed(string code, Guid postingId);
}

/// <summary>The parsed research answer.</summary>
internal sealed record ResearchAnswer(
    PostingDataState State, string? Url, string? Description, string? Remote, string? Salary, string? Note);
