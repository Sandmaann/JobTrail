namespace JobTrail.Application.Scoring;

/// <summary>Today's scoring budget and how many new postings wait for a score.</summary>
/// <param name="Day">The local day.</param>
/// <param name="Limit">Today's limit: the daily limit or the one raised by hand.</param>
/// <param name="DailyLimit">The configured daily limit.</param>
/// <param name="Used">Scoring calls made today.</param>
/// <param name="Waiting">New postings without a score.</param>
/// <param name="AiAvailable">False when no AI is configured; postings then stay unscored.</param>
public sealed record ScoringStatus(DateOnly Day, int Limit, int DailyLimit, int Used, int Waiting, bool AiAvailable);

/// <summary>"Score N more now": allows this many calls today on top of what is left.</summary>
public sealed record ScoreMoreInput(int Count);

/// <summary>"Raise today's limit to …": the limit for today only.</summary>
public sealed record TodayLimitInput(int Limit);
