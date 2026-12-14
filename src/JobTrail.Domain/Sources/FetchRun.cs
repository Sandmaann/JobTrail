using JobTrail.Domain.Common;

namespace JobTrail.Domain.Sources;

/// <summary>One fetch of one job source by the worker: when, how many postings, and the error if it failed.</summary>
public sealed class FetchRun : Entity
{
    /// <summary>Longest stored error message; longer ones are cut.</summary>
    public const int MaxErrorLength = 500;

    public FetchRun(string source, DateTimeOffset startedAt)
    {
        Source = Guard.Required(source, "Source");
        StartedAt = startedAt;
    }

    private FetchRun()
    {
    }

    public string Source { get; private set; } = string.Empty;

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset? FinishedAt { get; private set; }

    /// <summary>Postings the source returned, duplicates included.</summary>
    public int Fetched { get; private set; }

    /// <summary>Postings that were not known before.</summary>
    public int New { get; private set; }

    /// <summary>New postings dismissed right away by the filters of the search profile.</summary>
    public int Filtered { get; private set; }

    public string? Error { get; private set; }

    public void Finish(int fetched, int added, DateTimeOffset finishedAt, string? error = null, int filtered = 0)
    {
        Filtered = Guard.NotNegative(filtered, "Filtered") ?? 0;
        Fetched = Guard.NotNegative(fetched, "Fetched") ?? 0;
        New = Guard.NotNegative(added, "New") ?? 0;
        FinishedAt = finishedAt;
        Error = Guard.Optional(error) is { } e && e.Length > MaxErrorLength ? e[..MaxErrorLength] : Guard.Optional(error);
    }
}
