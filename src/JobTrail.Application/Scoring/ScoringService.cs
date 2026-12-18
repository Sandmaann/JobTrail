using System.Text.Json;
using JobTrail.Application.Ai;
using JobTrail.Application.Budgets;
using JobTrail.Application.Persistence;
using JobTrail.Application.Places;
using JobTrail.Domain.Budgets;
using JobTrail.Domain.Postings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace JobTrail.Application.Scoring;

/// <summary>AI scoring of new postings against the search profile, within the daily scoring limit.</summary>
public interface IScoringService
{
    /// <summary>
    /// Scores unscored new postings, newest first, as far as today's limit allows. Does nothing without AI. Postings that
    /// wait for the web research are left for later while research is left today, at most a day after they came in.
    /// Stops at the first failed call; the posting is tried again on the next run. Returns the number of scored postings.
    /// </summary>
    Task<int> ScoreDueAsync(CancellationToken cancellationToken);
}

internal sealed partial class ScoringService(
    IJobTrailDbContext db,
    IAiClient ai,
    IAiBudgets budgets,
    PlaceService places,
    TimeProvider time,
    ILogger<ScoringService> logger) : IScoringService
{
    /// <summary>
    /// Longest wait for the research before a pending posting is scored anyway, so a switched-off or failing research
    /// does not hold scoring up.
    /// </summary>
    internal static readonly TimeSpan MaxResearchWait = TimeSpan.FromDays(1);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<int> ScoreDueAsync(CancellationToken cancellationToken)
    {
        if (!ai.GetStatus().Available)
        {
            return 0;
        }

        await budgets.PruneAsync(cancellationToken);
        var day = await budgets.TodayAsync(AiBudgetKind.Scoring, cancellationToken);
        var dailyLimit = budgets.DailyLimit(AiBudgetKind.Scoring);
        var remaining = day.Remaining(dailyLimit);
        var profile = await db.SearchProfiles.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        if (remaining == 0 || profile is null)
        {
            await db.SaveChangesAsync(cancellationToken);
            return 0;
        }

        var researchDay = await budgets.TodayAsync(AiBudgetKind.Research, cancellationToken);
        var unscored = Unscored();
        if (researchDay.Remaining(budgets.DailyLimit(AiBudgetKind.Research)) > 0)
        {
            var waitSince = time.GetUtcNow() - MaxResearchWait;
            unscored = unscored.Where(p => p.DataState != PostingDataState.Pending || p.CreatedAt < waitSince);
        }

        var due = await unscored
            .OrderByDescending(p => p.CreatedAt)
            .Take(remaining)
            .Join(db.Companies, p => p.CompanyId, c => c.Id, (p, c) => new { Posting = p, Company = c.Name })
            .ToListAsync(cancellationToken);
        var scored = 0;
        foreach (var item in due)
        {
            day.CountCall();
            try
            {
                var (score, reasoning, gaps) = await ScoreAsync(profile, item.Posting, item.Company, cancellationToken);
                item.Posting.SetScore(score, reasoning, gaps, time.GetUtcNow());
                scored++;
            }
            catch (AiException e)
            {
                await db.SaveChangesAsync(cancellationToken);
                LogFailed(e.Code, item.Posting.Id);
                return scored;
            }

            await db.SaveChangesAsync(cancellationToken);
        }

        var left = day.Remaining(dailyLimit);
        if (scored > 0)
        {
            LogScored(scored, left);
        }

        return scored;
    }

    private async Task<(int Score, string? Reasoning, string? Gaps)> ScoreAsync(
        Domain.Search.SearchProfile profile, JobPosting posting, string company, CancellationToken cancellationToken)
    {
        var result = await ai.GenerateJsonAsync(
            new AiRequest(
                PostingScoringPrompt.Purpose,
                PostingScoringPrompt.Instructions,
                PostingScoringPrompt.BuildInput(profile, posting, company, places.DistanceKm(profile.Location, posting.Location)),
                PostingScoringPrompt.Schema,
                new AiRelatedEntity(nameof(JobPosting), posting.Id),
                MaxOutputTokens: 2000),
            cancellationToken);
        return Parse(result.Json);
    }

    /// <summary>Reads the AI answer; a score outside 0–100 or a wrong structure is an invalid response.</summary>
    internal static (int Score, string? Reasoning, string? Gaps) Parse(JsonElement json)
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

        if (answer?.Score is not (>= 0 and <= 100) and var score)
        {
            throw new AiException(AiErrorCodes.InvalidResponse, $"The AI score {answer?.Score} is outside 0–100.");
        }

        return (answer.Score!.Value, Clean(answer.Reasoning), Clean(answer.Gaps));
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private IQueryable<JobPosting> Unscored() => db.JobPostings.Where(p => p.Status == PostingStatus.New && p.ScoredAt == null);

    private sealed record Answer(int? Score, string? Reasoning, string? Gaps);

    [LoggerMessage(Level = LogLevel.Information, Message = "Scored {Count} postings, {Remaining} calls left today")]
    private partial void LogScored(int count, int remaining);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Scoring of posting {PostingId} failed ({Code}); trying again on the next run")]
    private partial void LogFailed(string code, Guid postingId);
}
