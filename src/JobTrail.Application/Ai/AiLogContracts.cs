namespace JobTrail.Application.Ai;

/// <summary>
/// Filter for the AI log. <c>From</c> is inclusive, <c>To</c> exclusive. <c>Page</c> starts at 1.
/// </summary>
public sealed record AiLogQuery(
    string? Purpose = null,
    bool? Succeeded = null,
    DateTimeOffset? From = null,
    DateTimeOffset? To = null,
    int Page = 1,
    int PageSize = AiLogQuery.DefaultPageSize)
{
    public const int DefaultPageSize = 50;

    public const int MaxPageSize = 200;
}

/// <summary>One AI call in the list, without the texts.</summary>
public sealed record AiLogSummary(
    Guid Id,
    DateTimeOffset CreatedAt,
    string Purpose,
    string? RelatedEntityType,
    Guid? RelatedEntityId,
    string Provider,
    string Model,
    int DurationMs,
    int? InputTokens,
    int? OutputTokens,
    decimal? EstimatedCostUsd,
    bool Succeeded,
    string? ErrorCode);

/// <summary>
/// Sums over AI calls. Calls without token or cost data count as zero; <c>EstimatedCostUsd</c> is therefore a lower bound
/// when some calls have no estimate.
/// </summary>
public sealed record AiLogTotals(
    int Calls,
    long InputTokens,
    long OutputTokens,
    decimal EstimatedCostUsd,
    long DurationMs);

/// <summary>Sums of one purpose.</summary>
public sealed record AiLogPurposeTotals(string Purpose, AiLogTotals Totals);

/// <summary>
/// One page of the AI log, newest first. <c>Purposes</c> are all purposes in the log (for the filter);
/// <c>RetentionDays</c> is how long entries are kept. <c>Totals</c> and <c>TotalsByPurpose</c> cover all entries that
/// match the filter, not only this page; purposes with the highest cost first.
/// </summary>
public sealed record AiLogPage(
    IReadOnlyList<AiLogSummary> Items,
    int TotalCount,
    int Page,
    int PageSize,
    IReadOnlyList<string> Purposes,
    int RetentionDays,
    AiLogTotals Totals,
    IReadOnlyList<AiLogPurposeTotals> TotalsByPurpose);

/// <summary>One AI call in full: what was sent and what came back.</summary>
public sealed record AiLogEntry(
    Guid Id,
    DateTimeOffset CreatedAt,
    string Purpose,
    string? RelatedEntityType,
    Guid? RelatedEntityId,
    string Provider,
    string Model,
    string Instructions,
    string Input,
    string? Response,
    int DurationMs,
    int? InputTokens,
    int? OutputTokens,
    decimal? EstimatedCostUsd,
    bool Succeeded,
    string? ErrorCode,
    string? ErrorMessage);
