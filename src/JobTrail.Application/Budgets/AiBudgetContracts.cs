using JobTrail.Domain.Budgets;

namespace JobTrail.Application.Budgets;

/// <summary>Today's daily limits of background AI work, and whether AI is configured at all.</summary>
public sealed record AiBudgetsResponse(bool AiAvailable, IReadOnlyList<AiBudgetStatus> Budgets);

/// <summary>One kind's budget for today.</summary>
/// <param name="Kind">Which work the budget is for.</param>
/// <param name="Day">The local day.</param>
/// <param name="Limit">Today's limit: the daily limit or the one set by hand.</param>
/// <param name="DailyLimit">The configured daily limit.</param>
/// <param name="Used">Calls made today.</param>
/// <param name="Waiting">Work waiting for this kind: unscored postings, unread alert mails, postings to research.</param>
public sealed record AiBudgetStatus(AiBudgetKind Kind, DateOnly Day, int Limit, int DailyLimit, int Used, int Waiting);

/// <summary>"N more now": allows this many calls today on top of what is left.</summary>
public sealed record AllowMoreInput(int Count);

/// <summary>"Set today's limit to …": the limit for today only.</summary>
public sealed record TodayLimitInput(int Limit);
