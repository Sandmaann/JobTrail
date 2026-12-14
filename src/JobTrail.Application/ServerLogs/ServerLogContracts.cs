using JobTrail.Domain.ServerLogs;

namespace JobTrail.Application.ServerLogs;

/// <summary>
/// Filter for the server log. <c>MinLevel</c> includes everything at least that serious. <c>Page</c> starts at 1.
/// </summary>
public sealed record ServerLogQuery(
    ServerLogLevel? MinLevel = null,
    ServerLogSource? Source = null,
    string? Category = null,
    int Page = 1,
    int PageSize = ServerLogQuery.DefaultPageSize)
{
    public const int DefaultPageSize = 50;

    public const int MaxPageSize = 200;
}

/// <summary>One warning or error of the app or the worker.</summary>
public sealed record ServerLogItem(
    Guid Id,
    DateTimeOffset CreatedAt,
    ServerLogLevel Level,
    ServerLogSource Source,
    string Category,
    string Message,
    string? Template,
    IReadOnlyDictionary<string, string?>? Properties,
    string? Exception);

/// <summary>
/// One page of the server log, newest first. <c>Categories</c> are all categories in the log (for the filter);
/// <c>RetentionDays</c> and <c>MaxEntries</c> say how much is kept.
/// </summary>
public sealed record ServerLogPage(
    IReadOnlyList<ServerLogItem> Items,
    int TotalCount,
    int Page,
    int PageSize,
    IReadOnlyList<string> Categories,
    int RetentionDays,
    int MaxEntries);
