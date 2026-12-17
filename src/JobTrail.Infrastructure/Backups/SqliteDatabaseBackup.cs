using System.Globalization;
using JobTrail.Application.Backups;
using JobTrail.Infrastructure.Persistence;
using JobTrail.Infrastructure.Storage;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace JobTrail.Infrastructure.Backups;

/// <summary>Backs up the SQLite database into single files named <c>jobtrail_2026-12-17_031500.db</c> (local time).</summary>
internal sealed class SqliteDatabaseBackup(
    DataDirectory data, IOptions<BackupOptions> options, IHostEnvironment environment, TimeProvider time) : IDatabaseBackup
{
    private const string Prefix = "jobtrail_";
    private const string Extension = ".db";
    private const string UnfinishedExtension = ".db.tmp";
    private const string TimestampFormat = "yyyy-MM-dd_HHmmss";

    private readonly string _folder = string.IsNullOrWhiteSpace(options.Value.Directory)
        ? data.Combine("backups")
        : Path.GetFullPath(options.Value.Directory, environment.ContentRootPath);

    public async Task<DatabaseBackupResult> CreateAsync(CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_folder);
        var now = time.GetLocalNow().DateTime;
        var name = Prefix + now.ToString(TimestampFormat, CultureInfo.InvariantCulture);
        var unfinished = Path.Combine(_folder, name + UnfinishedExtension);
        var finished = Path.Combine(_folder, name + Extension);

        // left over when the worker was stopped during a backup
        foreach (var file in Files(UnfinishedExtension))
        {
            File.Delete(file.Path);
        }

        try
        {
            await CopyAsync(unfinished, cancellationToken);
            await CheckAsync(unfinished, cancellationToken);
            File.Move(unfinished, finished);
        }
        finally
        {
            File.Delete(unfinished);
        }

        var expired = Files(Extension).Where(f => f.CreatedAt < now.AddDays(-options.Value.RetentionDays)).ToList();
        expired.ForEach(f => File.Delete(f.Path));
        return new DatabaseBackupResult(name + Extension, new FileInfo(finished).Length, expired.Count);
    }

    /// <summary>VACUUM INTO reads one consistent state while others write, and makes a single file without a WAL.</summary>
    private async Task CopyAsync(string target, CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(SqliteConnectionStrings.ForDataDirectory(data.Path));
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "VACUUM INTO $target";
        command.Parameters.AddWithValue("$target", target);

        // a large database on a slow disk may take longer than the usual timeout
        command.CommandTimeout = 0;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task CheckAsync(string path, CancellationToken cancellationToken)
    {
        var connectionString = new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false };
        await using var connection = new SqliteConnection(connectionString.ToString());
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA integrity_check";
        command.CommandTimeout = 0;
        if (await command.ExecuteScalarAsync(cancellationToken) is not "ok")
        {
            throw new InvalidDataException("The database backup is damaged and was discarded.");
        }
    }

    /// <summary>The job's own files; anything else in the folder is left alone.</summary>
    private IEnumerable<(string Path, DateTime CreatedAt)> Files(string extension)
    {
        foreach (var path in Directory.EnumerateFiles(_folder, $"{Prefix}*{extension}"))
        {
            var name = Path.GetFileName(path);
            if (name.EndsWith(extension, StringComparison.Ordinal)
                && DateTime.TryParseExact(
                    name[Prefix.Length..^extension.Length], TimestampFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var createdAt))
            {
                yield return (path, createdAt);
            }
        }
    }
}
