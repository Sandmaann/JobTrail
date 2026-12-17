using System.ComponentModel.DataAnnotations;

namespace JobTrail.Infrastructure.Backups;

/// <summary>Where database backups go and how long they are kept.</summary>
public sealed class BackupOptions
{
    public const string SectionName = "Backup";

    /// <summary>
    /// The backup folder. Relative paths are resolved against the content root; empty means the folder <c>backups</c>
    /// inside the data directory.
    /// </summary>
    public string? Directory { get; set; }

    [Range(1, 3650)]
    public int RetentionDays { get; set; } = 14;
}
