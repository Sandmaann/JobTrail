using JobTrail.Api.Tests.Infrastructure;
using JobTrail.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;

namespace JobTrail.Api.Tests;

public sealed class DatabaseMigrationTests : IDisposable
{
    private readonly TempDataDirectory _data = new();

    [Fact]
    public async Task Startup_creates_the_database_and_applies_all_migrations()
    {
        using (var factory = new ApiFactory(_data.Path))
        {
            factory.CreateClient().Dispose();

            await using var scope = factory.Services.CreateAsyncScope();
            var migrator = scope.ServiceProvider.GetRequiredService<IDatabaseMigrator>();
            Assert.False(await migrator.HasPendingMigrationsAsync(TestContext.Current.CancellationToken));
        }

        Assert.True(File.Exists(_data.DatabaseFile));
        Assert.Contains("Initial", await QueryAsync("SELECT MigrationId FROM __EFMigrationsHistory"));
    }

    [Fact]
    public async Task Database_uses_write_ahead_logging()
    {
        using (var factory = new ApiFactory(_data.Path))
        {
            factory.CreateClient().Dispose();
        }

        Assert.Equal(["wal"], await QueryAsync("PRAGMA journal_mode"));
    }

    [Fact]
    public void Startup_against_an_already_migrated_database_succeeds()
    {
        using (var first = new ApiFactory(_data.Path))
        {
            first.CreateClient().Dispose();
        }

        using var second = new ApiFactory(_data.Path);
        second.CreateClient().Dispose();
    }

    [Fact]
    public async Task Existing_postings_become_interesting()
    {
        var ct = TestContext.Current.CancellationToken;
        var options = new DbContextOptionsBuilder<JobTrailDbContext>()
            .UseSqlite(SqliteConnectionStrings.ForDataDirectory(_data.Path))
            .Options;
        await using (var db = new JobTrailDbContext(options))
        {
            await db.GetService<IMigrator>().MigrateAsync("20261211072431_AddApiTokens", ct);
        }

        await ExecuteAsync(
            "INSERT INTO Companies (Id, Name, NormalizedName, Kind) VALUES ('00000000-0000-0000-0000-000000000001', 'Example GmbH', 'example', 'Employer');"
            + "INSERT INTO JobPostings (Id, CompanyId, Title, CreatedAt) VALUES ('00000000-0000-0000-0000-000000000002', '00000000-0000-0000-0000-000000000001', 'Developer', 0);");

        await using (var db = new JobTrailDbContext(options))
        {
            await db.Database.MigrateAsync(ct);
        }

        Assert.Equal(["Interesting"], await QueryAsync("SELECT Status FROM JobPostings"));
    }

    [Fact]
    public async Task Scoring_counts_move_to_the_ai_budgets()
    {
        var ct = TestContext.Current.CancellationToken;
        var options = new DbContextOptionsBuilder<JobTrailDbContext>()
            .UseSqlite(SqliteConnectionStrings.ForDataDirectory(_data.Path))
            .Options;
        await using (var db = new JobTrailDbContext(options))
        {
            await db.GetService<IMigrator>().MigrateAsync("20261214101519_AddScoringDays", ct);
        }

        await ExecuteAsync("INSERT INTO ScoringDays (Day, Used, \"Limit\") VALUES ('2026-12-14', 12, 60);");

        await using (var db = new JobTrailDbContext(options))
        {
            await db.Database.MigrateAsync(ct);
        }

        Assert.Equal(["2026-12-14|Scoring|12|60"], await QueryAsync("SELECT Day || '|' || Kind || '|' || Used || '|' || \"Limit\" FROM AiBudgetDays"));
    }

    [Fact]
    public async Task Existing_postings_need_no_research()
    {
        var ct = TestContext.Current.CancellationToken;
        var options = new DbContextOptionsBuilder<JobTrailDbContext>()
            .UseSqlite(SqliteConnectionStrings.ForDataDirectory(_data.Path))
            .Options;
        await using (var db = new JobTrailDbContext(options))
        {
            await db.GetService<IMigrator>().MigrateAsync("20261214142730_AddMailIntakeAndAiBudgets", ct);
        }

        await ExecuteAsync(
            "INSERT INTO Companies (Id, Name, NormalizedName, Kind) VALUES ('00000000-0000-0000-0000-000000000001', 'Example GmbH', 'example', 'Employer');"
            + "INSERT INTO JobPostings (Id, CompanyId, Title, CreatedAt, Status) VALUES ('00000000-0000-0000-0000-000000000002', '00000000-0000-0000-0000-000000000001', 'Developer', 0, 'New');");

        await using (var db = new JobTrailDbContext(options))
        {
            await db.Database.MigrateAsync(ct);
        }

        Assert.Equal(["NotRequired"], await QueryAsync("SELECT DataState FROM JobPostings"));
    }

    [Fact]
    public async Task Existing_mail_settings_get_the_default_alias_domains()
    {
        var ct = TestContext.Current.CancellationToken;
        var options = new DbContextOptionsBuilder<JobTrailDbContext>()
            .UseSqlite(SqliteConnectionStrings.ForDataDirectory(_data.Path))
            .Options;
        await using (var db = new JobTrailDbContext(options))
        {
            await db.GetService<IMigrator>().MigrateAsync("20261218141341_AddMailRunAddress", ct);
        }

        await ExecuteAsync("INSERT INTO MailSettings (Id, AllowedSenders) VALUES ('00000000-0000-0000-0000-000000000001', '[\"xing.com\"]');");

        await using (var db = new JobTrailDbContext(options))
        {
            await db.Database.MigrateAsync(ct);
            var settings = await db.MailSettings.SingleAsync(ct);
            Assert.Equal(JobTrail.Domain.Mail.MailSettings.DefaultAliasDomains, settings.AliasDomains);
            Assert.Null(settings.ReprocessRequestedAt);
        }
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new SqliteConnection($"Data Source={_data.DatabaseFile}");
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    private async Task<List<string>> QueryAsync(string sql)
    {
        await using var connection = new SqliteConnection($"Data Source={_data.DatabaseFile}");
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        var values = new List<string>();
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            values.Add(reader.GetString(0));
        }

        return values.Select(v => v.EndsWith("_Initial", StringComparison.Ordinal) ? "Initial" : v).ToList();
    }

    public void Dispose() => _data.Dispose();
}
