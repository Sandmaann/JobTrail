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

    [Fact]
    public async Task Sums_all_matching_entries_overall_and_per_purpose()
    {
        await using var context = _database.CreateContext();
        context.AiCallLogs.AddRange(
            Entry(Now, "scoring", new AiCallOutcome(1000, "{}", InputTokens: 100, OutputTokens: 20, EstimatedCostUsd: 0.010m)),
            Entry(Now, "scoring", new AiCallOutcome(3000, "{}", InputTokens: 300, OutputTokens: 40, EstimatedCostUsd: 0.025m)),
            Entry(Now, "research", new AiCallOutcome(5000, "{}", InputTokens: 50, OutputTokens: 10, EstimatedCostUsd: 0.100m)));
        await context.SaveChangesAsync(Ct);
        var service = new AiLogService(context, Options.Create(new AiOptions()), new FakeTimeProvider(Now));

        // Page size 1: the sums still cover every matching entry.
        var page = await service.ListAsync(new AiLogQuery(From: Now.AddMinutes(-1), PageSize: 1), Ct);

        Assert.Single(page.Items);
        // The "today" entry from the setup has no token or cost data and counts as zero.
        Assert.Equal(new AiLogTotals(4, 450, 70, 0.135m, 9100), page.Totals);
        Assert.Equal(["research", "scoring", "today"], page.TotalsByPurpose.Select(p => p.Purpose));
        Assert.Equal(new AiLogTotals(2, 400, 60, 0.035m, 4000), page.TotalsByPurpose[1].Totals);

        var scoringOnly = await service.ListAsync(new AiLogQuery(Purpose: "scoring"), Ct);
        Assert.Equal(new AiLogTotals(2, 400, 60, 0.035m, 4000), scoringOnly.Totals);
        Assert.Equal("scoring", Assert.Single(scoringOnly.TotalsByPurpose).Purpose);
    }

    private static AiCallLog Entry(DateTimeOffset createdAt, string purpose, AiCallOutcome outcome)
    {
        var log = new AiCallLog(new AiCallData(purpose, null, null, "Fake", "fake-model", "Instructions", "Input"), createdAt);
        log.Complete(outcome);
        return log;
    }

    private static AiCallLog Entry(DateTimeOffset createdAt, string purpose)
    {
        var log = new AiCallLog(new AiCallData(purpose, null, null, "Fake", "fake-model", "Instructions", "Input"), createdAt);
        log.Complete(new AiCallOutcome(100, "{}"));
        return log;
    }
}
