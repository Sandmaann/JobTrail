using System.Text.Json;
using JobTrail.Application.Ai;
using JobTrail.Application.Persistence;
using JobTrail.Domain.Postings;
using JobTrail.Domain.Scoring;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JobTrail.Application.Scoring;

/// <summary>AI scoring of new postings against the search profile, within a daily limit.</summary>
public interface IScoringService
{
    Task<ScoringStatus> GetStatusAsync(CancellationToken cancellationToken);

    /// <summary>Allows <see cref="ScoreMoreInput.Count"/> more scoring calls today; the worker picks them up on its next run.</summary>
    Task<ScoringStatus> ScoreMoreAsync(ScoreMoreInput input, CancellationToken cancellationToken);

    /// <summary>Sets the limit for today only.</summary>
    Task<ScoringStatus> SetTodayLimitAsync(TodayLimitInput input, CancellationToken cancellationToken);

    /// <summary>
    /// Scores unscored new postings, newest first, as far as today's limit allows. Does nothing without AI. Stops at the
    /// first failed call; the posting is tried again on the next run. Returns the number of scored postings.
    /// </summary>
    Task<int> ScoreDueAsync(CancellationToken cancellationToken);
}

internal sealed partial class ScoringService(
    IJobTrailDbContext db,
    IAiClient ai,
    IOptions<ScoringOptions> options,
    TimeProvider time,
    ILogger<ScoringService> logger) : IScoringService
{
    /// <summary>Days kept for the record of used calls.</summary>
    private const int KeepDays = 30;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly int _dailyLimit = options.Value.DailyLimit;

    public async Task<ScoringStatus> GetStatusAsync(CancellationToken cancellationToken)
    {
        var today = Today();
        var day = await db.ScoringDays.FindAsync([today], cancellationToken) ?? new ScoringDay(today);
        return await StatusAsync(day, cancellationToken);
    }

    public async Task<ScoringStatus> ScoreMoreAsync(ScoreMoreInput input, CancellationToken cancellationToken)
    {
        var day = await TodayAsync(cancellationToken);
        day.Allow(input.Count, _dailyLimit);
        await db.SaveChangesAsync(cancellationToken);
        return await StatusAsync(day, cancellationToken);
    }

    public async Task<ScoringStatus> SetTodayLimitAsync(TodayLimitInput input, CancellationToken cancellationToken)
    {
        var day = await TodayAsync(cancellationToken);
        day.SetLimit(input.Limit);
        await db.SaveChangesAsync(cancellationToken);
        return await StatusAsync(day, cancellationToken);
    }

    public async Task<int> ScoreDueAsync(CancellationToken cancellationToken)
    {
        if (!ai.GetStatus().Available)
        {
            return 0;
        }

        var day = await TodayAsync(cancellationToken);
        await db.ScoringDays.Where(d => d.Day < day.Day.AddDays(-KeepDays)).ExecuteDeleteAsync(cancellationToken);
        var remaining = day.Remaining(_dailyLimit);
        var profile = await db.SearchProfiles.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        if (remaining == 0 || profile is null)
        {
            await db.SaveChangesAsync(cancellationToken);
            return 0;
        }

        var due = await Unscored()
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

        var left = day.Remaining(_dailyLimit);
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
                PostingScoringPrompt.BuildInput(profile, posting, company),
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

    private async Task<ScoringDay> TodayAsync(CancellationToken cancellationToken)
    {
        var today = Today();
        if (await db.ScoringDays.FindAsync([today], cancellationToken) is { } day)
        {
            return day;
        }

        day = new ScoringDay(today);
        db.ScoringDays.Add(day);
        return day;
    }

    private async Task<ScoringStatus> StatusAsync(ScoringDay day, CancellationToken cancellationToken) =>
        new(day.Day, day.EffectiveLimit(_dailyLimit), _dailyLimit, day.Used, await Unscored().CountAsync(cancellationToken), ai.GetStatus().Available);

    private DateOnly Today() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time.GetUtcNow(), time.LocalTimeZone).DateTime);

    private sealed record Answer(int? Score, string? Reasoning, string? Gaps);

    [LoggerMessage(Level = LogLevel.Information, Message = "Scored {Count} postings, {Remaining} calls left today")]
    private partial void LogScored(int count, int remaining);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Scoring of posting {PostingId} failed ({Code}); trying again on the next run")]
    private partial void LogFailed(string code, Guid postingId);
}
