using JobTrail.Infrastructure.Persistence;
using JobTrail.Worker.Database;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace JobTrail.Worker.Tests;

public sealed class DatabaseReadinessServiceTests
{
    private readonly FakeTimeProvider _time = new();
    private readonly FakeMigrator _migrator = new();
    private readonly DatabaseReadiness _readiness = new();

    [Fact]
    public async Task Is_ready_immediately_when_no_migrations_are_pending()
    {
        _migrator.Results.Enqueue(false);

        await RunUntilAsync(() => _readiness.IsReady);

        Assert.True(_readiness.IsReady);
    }

    [Fact]
    public async Task Waits_until_the_app_has_applied_the_migrations()
    {
        _migrator.Results.Enqueue(true);
        _migrator.Results.Enqueue(false);

        using var service = await StartAsync();
        await WaitForCallsAsync(1);
        Assert.False(_readiness.IsReady);

        await AdvanceUntilReadyAsync();

        Assert.True(_readiness.IsReady);
        await service.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Retries_when_the_check_fails()
    {
        _migrator.Results.Enqueue(null);
        _migrator.Results.Enqueue(false);

        using var service = await StartAsync();
        await WaitForCallsAsync(1);
        Assert.False(_readiness.IsReady);

        await AdvanceUntilReadyAsync();

        Assert.True(_readiness.IsReady);
        Assert.Equal(2, _migrator.Calls);
        await service.StopAsync(CancellationToken.None);
    }

    private async Task<DatabaseReadinessService> StartAsync()
    {
        var services = new ServiceCollection()
            .AddScoped<IDatabaseMigrator>(_ => _migrator)
            .BuildServiceProvider();
        var service = new DatabaseReadinessService(
            services.GetRequiredService<IServiceScopeFactory>(),
            _readiness,
            _time,
            NullLogger<DatabaseReadinessService>.Instance);
        await service.StartAsync(TestContext.Current.CancellationToken);
        return service;
    }

    private async Task RunUntilAsync(Func<bool> condition)
    {
        using var service = await StartAsync();
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition() && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        await service.StopAsync(CancellationToken.None);
    }

    private async Task WaitForCallsAsync(int count)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (_migrator.Calls < count && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
    }

    /// <summary>Advances fake time in poll steps; robust against the service not having reached its delay yet.</summary>
    private async Task AdvanceUntilReadyAsync()
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!_readiness.IsReady && DateTime.UtcNow < deadline)
        {
            _time.Advance(DatabaseReadinessService.PollInterval);
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }
    }

    /// <summary>Returns queued results; <c>null</c> simulates a failing check.</summary>
    private sealed class FakeMigrator : IDatabaseMigrator
    {
        private int _calls;

        public Queue<bool?> Results { get; } = new();

        public int Calls => Volatile.Read(ref _calls);

        public Task MigrateAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<bool> HasPendingMigrationsAsync(CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _calls);
            var result = Results.Count > 0 ? Results.Dequeue() : false;
            return result is null
                ? Task.FromException<bool>(new InvalidOperationException("Database unavailable"))
                : Task.FromResult(result.Value);
        }
    }
}
