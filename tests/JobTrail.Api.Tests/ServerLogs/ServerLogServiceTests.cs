using JobTrail.Api.Tests.Ai;
using JobTrail.Application.ServerLogs;
using JobTrail.Domain.ServerLogs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace JobTrail.Api.Tests.ServerLogs;

public sealed class ServerLogServiceTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);

    private AiTestDatabase _database = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => _database = await AiTestDatabase.CreateAsync(Ct);

    public ValueTask DisposeAsync()
    {
        _database.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Prunes_entries_older_than_the_retention_period_and_above_the_maximum()
    {
        await using (var seed = _database.CreateContext())
        {
            seed.ServerLogEntries.Add(Entry(Now.AddDays(-15), "expired"));
            for (var i = 0; i < 103; i++)
            {
                seed.ServerLogEntries.Add(Entry(Now.AddMinutes(-i), $"recent-{i}"));
            }

            await seed.SaveChangesAsync(Ct);
        }

        await using var context = _database.CreateContext();
        var service = new ServerLogService(
            context, Options.Create(new ServerLogOptions { RetentionDays = 14, MaxEntries = 100 }), new FakeTimeProvider(Now));

        var deleted = await service.PruneAsync(Ct);

        Assert.Equal(4, deleted);
        var kept = await context.ServerLogEntries.Select(e => e.Message).ToListAsync(Ct);
        Assert.Equal(100, kept.Count);
        Assert.DoesNotContain("expired", kept);
        Assert.Contains("recent-0", kept);
        Assert.Contains("recent-99", kept);
        Assert.DoesNotContain("recent-100", kept);
    }

    private static ServerLogEntry Entry(DateTimeOffset at, string message) =>
        new(at, ServerLogLevel.Warning, ServerLogSource.App, "Category", message, null, null, null);
}
