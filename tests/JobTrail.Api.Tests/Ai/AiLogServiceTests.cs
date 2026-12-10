using JobTrail.Application.Ai;
using JobTrail.Domain.Ai;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace JobTrail.Api.Tests.Ai;

public sealed class AiLogServiceTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    private AiTestDatabase _database = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _database = await AiTestDatabase.CreateAsync(Ct);
        await using var context = _database.CreateContext();
        context.AiCallLogs.AddRange(Entry(Now.AddDays(-91), "old"), Entry(Now.AddDays(-89), "recent"), Entry(Now, "today"));
        await context.SaveChangesAsync(Ct);
    }

    public ValueTask DisposeAsync()
    {
        _database.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Deletes_only_entries_older_than_the_retention_period()
    {
        await using var context = _database.CreateContext();
        var service = new AiLogService(context, Options.Create(new AiOptions { LogRetentionDays = 90 }), new FakeTimeProvider(Now));

        var deleted = await service.DeleteExpiredAsync(Ct);

        Assert.Equal(1, deleted);
        Assert.Equal(["recent", "today"], await context.AiCallLogs.Select(l => l.Purpose).OrderBy(p => p).ToListAsync(Ct));
    }

    [Fact]
    public async Task Deletes_all_entries()
    {
        await using var context = _database.CreateContext();
        var service = new AiLogService(context, Options.Create(new AiOptions()), new FakeTimeProvider(Now));

        Assert.Equal(3, await service.DeleteAllAsync(Ct));
        Assert.False(await context.AiCallLogs.AnyAsync(Ct));
    }

    private static AiCallLog Entry(DateTimeOffset createdAt, string purpose)
    {
        var log = new AiCallLog(new AiCallData(purpose, null, null, "Fake", "fake-model", "Instructions", "Input"), createdAt);
        log.Complete(new AiCallOutcome(100, "{}"));
        return log;
    }
}
