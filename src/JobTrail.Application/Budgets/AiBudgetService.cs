using JobTrail.Application.Ai;
using JobTrail.Application.Persistence;
using JobTrail.Domain.Budgets;
using JobTrail.Domain.Postings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace JobTrail.Application.Budgets;

/// <summary>Today's daily limits of background AI work and the manual override; the worker picks changes up on its next run.</summary>
public interface IAiBudgetService
{
    Task<AiBudgetsResponse> GetAsync(CancellationToken cancellationToken);

    Task<AiBudgetsResponse> AllowMoreAsync(AiBudgetKind kind, AllowMoreInput input, CancellationToken cancellationToken);

    Task<AiBudgetsResponse> SetTodayLimitAsync(AiBudgetKind kind, TodayLimitInput input, CancellationToken cancellationToken);
}

/// <summary>Used by the worker jobs: today's record of a kind and its configured limit.</summary>
internal interface IAiBudgets
{
    int DailyLimit(AiBudgetKind kind);

    /// <summary>Today's record, added to the context when new; the caller saves.</summary>
    Task<AiBudgetDay> TodayAsync(AiBudgetKind kind, CancellationToken cancellationToken);

    /// <summary>Deletes records older than 30 days.</summary>
    Task PruneAsync(CancellationToken cancellationToken);
}

internal sealed class AiBudgetService(IJobTrailDbContext db, IAiClient ai, IOptions<AiBudgetOptions> options, TimeProvider time)
    : IAiBudgetService, IAiBudgets
{
    private const int KeepDays = 30;
    private readonly AiBudgetOptions _options = options.Value;

    public int DailyLimit(AiBudgetKind kind) => _options.DailyLimit(kind);

    public async Task<AiBudgetDay> TodayAsync(AiBudgetKind kind, CancellationToken cancellationToken)
    {
        var today = Today();
        if (await db.AiBudgetDays.FindAsync([today, kind], cancellationToken) is { } day)
        {
            return day;
        }

        day = new AiBudgetDay(today, kind);
        db.AiBudgetDays.Add(day);
        return day;
    }

    public Task PruneAsync(CancellationToken cancellationToken)
    {
        var oldest = Today().AddDays(-KeepDays);
        return db.AiBudgetDays.Where(d => d.Day < oldest).ExecuteDeleteAsync(cancellationToken);
    }

    public async Task<AiBudgetsResponse> GetAsync(CancellationToken cancellationToken)
    {
        var today = Today();
        var days = await db.AiBudgetDays.Where(d => d.Day == today).ToDictionaryAsync(d => d.Kind, cancellationToken);
        var budgets = new List<AiBudgetStatus>();
        foreach (var kind in Enum.GetValues<AiBudgetKind>())
        {
            var day = days.GetValueOrDefault(kind) ?? new AiBudgetDay(today, kind);
            budgets.Add(new AiBudgetStatus(kind, today, day.EffectiveLimit(DailyLimit(kind)), DailyLimit(kind), day.Used,
                await WaitingAsync(kind, cancellationToken)));
        }

        return new AiBudgetsResponse(ai.GetStatus().Available, budgets);
    }

    public async Task<AiBudgetsResponse> AllowMoreAsync(AiBudgetKind kind, AllowMoreInput input, CancellationToken cancellationToken)
    {
        (await TodayAsync(Defined(kind), cancellationToken)).Allow(input.Count, DailyLimit(kind));
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(cancellationToken);
    }

    public async Task<AiBudgetsResponse> SetTodayLimitAsync(AiBudgetKind kind, TodayLimitInput input, CancellationToken cancellationToken)
    {
        (await TodayAsync(Defined(kind), cancellationToken)).SetLimit(input.Limit);
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(cancellationToken);
    }

    private static AiBudgetKind Defined(AiBudgetKind kind) =>
        Enum.IsDefined(kind)
            ? kind
            : throw new Domain.Common.DomainException(Domain.Common.DomainErrorCodes.OutOfRange, "Unknown budget kind.");

    private async Task<int> WaitingAsync(AiBudgetKind kind, CancellationToken cancellationToken) => kind switch
    {
        AiBudgetKind.Scoring => await db.JobPostings.CountAsync(p => p.Status == PostingStatus.New && p.ScoredAt == null, cancellationToken),
        AiBudgetKind.MailExtraction => await db.MailRuns.OrderByDescending(r => r.StartedAt).Select(r => r.Waiting).FirstOrDefaultAsync(cancellationToken),
        AiBudgetKind.Research => await db.JobPostings.CountAsync(
            p => p.DataState == PostingDataState.Pending && p.Status != PostingStatus.Dismissed, cancellationToken),
        _ => 0,
    };

    private DateOnly Today() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time.GetUtcNow(), time.LocalTimeZone).DateTime);
}
