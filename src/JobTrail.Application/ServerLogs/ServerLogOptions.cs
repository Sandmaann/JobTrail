using System.ComponentModel.DataAnnotations;

namespace JobTrail.Application.ServerLogs;

/// <summary>Settings of the server log (section <c>ServerLog</c>).</summary>
public sealed class ServerLogOptions
{
    public const string SectionName = "ServerLog";

    /// <summary>Entries older than this are deleted.</summary>
    [Range(1, 365)]
    public int RetentionDays { get; set; } = 14;

    /// <summary>At most this many entries are kept; the oldest go first.</summary>
    [Range(100, 100_000)]
    public int MaxEntries { get; set; } = 5_000;
}
