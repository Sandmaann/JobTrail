using JobTrail.Application.Backups;
using JobTrail.Application.Scheduling;

namespace JobTrail.Worker.Jobs;

/// <summary>Backs up the database and deletes backups older than <c>Backup:RetentionDays</c>.</summary>
public sealed partial class DatabaseBackupJob(IDatabaseBackup backup, ILogger<DatabaseBackupJob> logger) : IScheduledJob
{
    public const string JobName = "DatabaseBackup";

    public string Name => JobName;

    public async Task ExecuteAsync(CancellationToken cancellationToken)
    {
        var result = await backup.CreateAsync(cancellationToken);
        LogCreated(result.FileName, result.Size, result.Deleted);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Database backup {File} created ({Size} bytes), {Deleted} expired backups deleted")]
    private partial void LogCreated(string file, long size, int deleted);
}
