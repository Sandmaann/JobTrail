using JobTrail.Domain.Common;

namespace JobTrail.Domain.Budgets;

/// <summary>Kinds of background AI work, each with its own daily limit.</summary>
public enum AiBudgetKind
{
    /// <summary>Scoring a posting against the search profile.</summary>
    Scoring = 0,

    /// <summary>Extracting the postings of one alert mail.</summary>
    MailExtraction = 1,

    /// <summary>Looking for the original of a posting on the web.</summary>
    Research = 2,
}

/// <summary>AI calls of one kind on one local day and, if set, that day's own limit instead of the configured daily limit.</summary>
public sealed class AiBudgetDay
{
    public const int MaxLimit = 1000;

    public AiBudgetDay(DateOnly day, AiBudgetKind kind)
    {
        Day = day;
        Kind = kind;
    }

    private AiBudgetDay()
    {
    }

    public DateOnly Day { get; private set; }

    public AiBudgetKind Kind { get; private set; }

    /// <summary>AI calls made on this day, failed ones included.</summary>
    public int Used { get; private set; }

    /// <summary>Limit for this day only, set by hand; null means the configured daily limit.</summary>
    public int? Limit { get; private set; }

    public int EffectiveLimit(int defaultLimit) => Limit ?? defaultLimit;

    public int Remaining(int defaultLimit) => Math.Max(0, EffectiveLimit(defaultLimit) - Used);

    public void CountCall() => Used++;

    /// <summary>Sets this day's limit ("raise today's limit to …").</summary>
    public void SetLimit(int limit) => Limit = Guard.Range(limit, 0, MaxLimit, nameof(Limit));

    /// <summary>Allows <paramref name="count"/> more calls than are left now ("N more now").</summary>
    public void Allow(int count, int defaultLimit)
    {
        Guard.Range(count, 1, MaxLimit, "Count");
        SetLimit(Math.Min(MaxLimit, Math.Max(EffectiveLimit(defaultLimit), Used) + count));
    }
}
