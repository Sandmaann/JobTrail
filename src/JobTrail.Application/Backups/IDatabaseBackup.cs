namespace JobTrail.Application.Backups;

/// <param name="FileName">Name of the new backup in the backup folder.</param>
/// <param name="Size">Size in bytes.</param>
/// <param name="Deleted">How many expired backups were deleted.</param>
public sealed record DatabaseBackupResult(string FileName, long Size, int Deleted);

/// <summary>Copies of the database in the backup folder.</summary>
public interface IDatabaseBackup
{
    /// <summary>
    /// Makes a consistent, checked copy while the database is in use, then deletes expired backups. If the copy fails,
    /// the old backups stay.
    /// </summary>
    Task<DatabaseBackupResult> CreateAsync(CancellationToken cancellationToken);
}
