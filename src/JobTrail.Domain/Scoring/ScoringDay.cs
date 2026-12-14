using JobTrail.Domain.Common;

namespace JobTrail.Domain.Scoring;

/// <summary>Scoring calls of one local day and, if set, that day's own limit instead of the configured daily limit.</summary>
public sealed class ScoringDay
{
    public const int MaxLimit = 1000;

    public ScoringDay(DateOnly day)
    {
        Day = day;
    }

    private ScoringDay()
    {
    }

    public DateOnly Day { get; private set; }

    /// <summary>AI calls made for scoring on this day, failed ones included.</summary>
    public int Used { get; private set; }

    /// <summary>Limit for this day only, set by hand; null means the configured daily limit.</summary>
    public int? Limit { get; private set; }

    public int EffectiveLimit(int defaultLimit) => Limit ?? defaultLimit;

    public int Remaining(int defaultLimit) => Math.Max(0, EffectiveLimit(defaultLimit) - Used);

    public void CountCall() => Used++;

    /// <summary>Sets this day's limit ("raise today's limit to …").</summary>
    public void SetLimit(int limit) => Limit = Guard.Range(limit, 0, MaxLimit, nameof(Limit));

    /// <summary>Allows <paramref name="count"/> more calls than are left now ("score N more now").</summary>
    public void Allow(int count, int defaultLimit)
    {
        Guard.Range(count, 1, MaxLimit, "Count");
        SetLimit(Math.Min(MaxLimit, Math.Max(EffectiveLimit(defaultLimit), Used) + count));
    }
}
