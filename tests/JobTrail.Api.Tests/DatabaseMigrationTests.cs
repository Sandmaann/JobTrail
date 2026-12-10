using JobTrail.Api.Tests.Infrastructure;
using JobTrail.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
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
