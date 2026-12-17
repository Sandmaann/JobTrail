using JobTrail.Application.Backups;
using JobTrail.Infrastructure;
using JobTrail.Worker.Jobs;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace JobTrail.Worker.Tests;

public sealed class DatabaseBackupJobTests : IDisposable
{
    private readonly string _data = Directory.CreateTempSubdirectory("jobtrail-backup-").FullName;
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 17, 3, 15, 0, TimeSpan.Zero));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private string Backups => Path.Combine(_data, "backups");

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_data, recursive: true);
    }

    [Fact]
    public async Task Copies_the_database_while_it_is_in_use()
    {
        await using var app = await OpenDatabaseAsync();
        await ExecuteAsync(app, "INSERT INTO Notes VALUES ('saved')");
        await using var open = await app.BeginTransactionAsync(Ct);
        await ExecuteAsync(app, "INSERT INTO Notes VALUES ('not committed')");

        await RunAsync();

        var backup = Assert.Single(Directory.GetFiles(Backups));
        Assert.Equal("jobtrail_2026-12-17_031500.db", Path.GetFileName(backup));
        Assert.Equal(["saved"], await ReadNotesAsync(backup));
    }

    [Fact]
    public async Task Deletes_only_its_own_expired_backups()
    {
        await using var app = await OpenDatabaseAsync();
        Directory.CreateDirectory(Backups);
        string[] files =
        [
            "jobtrail_2026-12-03_031459.db", "jobtrail_2026-12-03_031500.db", "jobtrail_2026-12-16_031500.db.tmp",
            "jobtrail_before-update.db", "jobtrail_2020-01-01_000000.db.zip", "photo.jpg",
        ];
        foreach (var file in files)
        {
            await File.WriteAllTextAsync(Path.Combine(Backups, file), "x", Ct);
        }

        await RunAsync();

        Assert.Equal(
            ["jobtrail_2020-01-01_000000.db.zip", "jobtrail_2026-12-03_031500.db", "jobtrail_2026-12-17_031500.db", "jobtrail_before-update.db", "photo.jpg"],
            Directory.GetFiles(Backups).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Failed_backup_keeps_the_old_ones()
    {
        await File.WriteAllTextAsync(Path.Combine(_data, "jobtrail.db"), new string('x', 5000), Ct);
        Directory.CreateDirectory(Backups);
        await File.WriteAllTextAsync(Path.Combine(Backups, "jobtrail_2026-01-01_031500.db"), "old", Ct);

        await Assert.ThrowsAsync<SqliteException>(() => RunAsync());

        Assert.Equal(["jobtrail_2026-01-01_031500.db"], Directory.GetFiles(Backups).Select(Path.GetFileName));
    }

    [Fact]
    public async Task Uses_the_configured_folder_and_days()
    {
        await using var app = await OpenDatabaseAsync();
        var folder = Path.Combine(_data, "other disk");
        await RunAsync(folder, days: 1);
        _time.Advance(TimeSpan.FromDays(1));
        await RunAsync(folder, days: 1);
        _time.Advance(TimeSpan.FromDays(1));

        await RunAsync(folder, days: 1);

        Assert.Equal(
            ["jobtrail_2026-12-18_031500.db", "jobtrail_2026-12-19_031500.db"],
            Directory.GetFiles(folder).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.False(Directory.Exists(Backups));
    }

    private async Task RunAsync(string? folder = null, int days = 14)
    {
        var builder = Host.CreateEmptyApplicationBuilder(null);
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Storage:DataDirectory"] = _data,
            ["Backup:Directory"] = folder,
            ["Backup:RetentionDays"] = days.ToString(System.Globalization.CultureInfo.InvariantCulture),
        });
        builder.Services.AddInfrastructure(builder.Configuration);
        builder.Services.AddSingleton<TimeProvider>(_time);
        using var host = builder.Build();
        var job = new DatabaseBackupJob(host.Services.GetRequiredService<IDatabaseBackup>(), NullLogger<DatabaseBackupJob>.Instance);
        await job.ExecuteAsync(Ct);
    }

    private async Task<SqliteConnection> OpenDatabaseAsync()
    {
        var connection = new SqliteConnection($"Data Source={Path.Combine(_data, "jobtrail.db")}");
        await connection.OpenAsync(Ct);
        await ExecuteAsync(connection, "PRAGMA journal_mode=WAL; CREATE TABLE Notes (Text TEXT)");
        return connection;
    }

    private static async Task ExecuteAsync(SqliteConnection connection, string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(Ct);
    }

    private static async Task<List<string>> ReadNotesAsync(string path)
    {
        await using var connection = new SqliteConnection($"Data Source={path};Mode=ReadOnly;Pooling=False");
        await connection.OpenAsync(Ct);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT Text FROM Notes";
        await using var reader = await command.ExecuteReaderAsync(Ct);
        var notes = new List<string>();
        while (await reader.ReadAsync(Ct))
        {
            notes.Add(reader.GetString(0));
        }

        return notes;
    }
}
