using JobTrail.Application.Scheduling;
using JobTrail.Worker.Database;
using JobTrail.Worker.Scheduling;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace JobTrail.Worker.Tests;

public sealed class SchedulerServiceTests : IAsyncDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 1, 5, 10, 0, 30, TimeSpan.Zero);

    private readonly FakeTimeProvider _time = new(Start);
    private readonly DatabaseReadiness _readiness = new();
    private readonly WorkerOptions _options = new();
    private readonly RecordingJob _job;
    private SchedulerService? _service;

    public SchedulerServiceTests()
    {
        _time.SetLocalTimeZone(TimeZoneInfo.Utc);
        _readiness.MarkReady();
        _job = new RecordingJob("Sample", _time);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Runs_a_job_when_it_is_due()
    {
        Schedule("Sample", "* * * * *");
        await StartAsync();

        await AdvanceAsync(TimeSpan.FromSeconds(29));
        Assert.Equal(0, _job.Runs);

        await AdvanceAsync(TimeSpan.FromSeconds(1));
        await WaitUntilAsync(() => _job.Runs == 1, TimeSpan.FromSeconds(5));

        Assert.Equal(1, _job.Runs);
    }

    [Fact]
    public async Task Runs_a_job_at_every_occurrence()
    {
        Schedule("Sample", "*/5 * * * *");
        await StartAsync();

        for (var i = 1; i <= 3; i++)
        {
            await AdvanceUntilAsync(() => _job.Runs == i, TimeSpan.FromMinutes(5));
        }

        Assert.Equal(new DateTimeOffset(2026, 1, 5, 10, 15, 0, TimeSpan.Zero), _job.LastRunAt);
    }

    [Fact]
    public async Task Does_not_run_a_disabled_job()
    {
        Schedule("Sample", "* * * * *", enabled: false);
        await StartAsync();

        await AdvanceAsync(TimeSpan.FromMinutes(5));

        Assert.Equal(0, _job.Runs);
    }

    [Fact]
    public async Task Does_not_run_a_job_without_schedule()
    {
        await StartAsync();

        await AdvanceAsync(TimeSpan.FromMinutes(5));

        Assert.Equal(0, _job.Runs);
    }

    [Fact]
    public async Task A_failing_job_runs_again_at_its_next_occurrence()
    {
        Schedule("Sample", "* * * * *");
        _job.FailNextRun = true;
        await StartAsync();

        await AdvanceUntilAsync(() => _job.Runs == 1, TimeSpan.FromMinutes(1));
        await AdvanceUntilAsync(() => _job.Runs == 2, TimeSpan.FromMinutes(1));

        Assert.Equal(2, _job.Runs);
    }

    [Fact]
    public async Task A_job_never_runs_twice_in_parallel()
    {
        Schedule("Sample", "* * * * *");
        _job.Block = new TaskCompletionSource();
        await StartAsync();

        await AdvanceUntilAsync(() => _job.Runs == 1, TimeSpan.FromMinutes(1));
        await AdvanceAsync(TimeSpan.FromMinutes(5));

        Assert.Equal(1, _job.Runs);
        Assert.Equal(1, _job.MaxConcurrency);
    }

    [Fact]
    public async Task Waits_for_the_database_before_running_jobs()
    {
        var notReady = new DatabaseReadiness();
        Schedule("Sample", "* * * * *");
        await StartAsync(notReady);

        await AdvanceAsync(TimeSpan.FromMinutes(3));

        Assert.Equal(0, _job.Runs);
    }

    [Theory]
    [InlineData("not a cron")]
    [InlineData("")]
    [InlineData("0 0 * * * *")]
    public void Rejects_invalid_cron_expressions(string cron)
    {
        Schedule("Sample", cron);

        var result = new WorkerOptionsValidator().Validate(null, _options);

        Assert.True(result.Failed);
    }

    [Fact]
    public void Ignores_cron_of_disabled_jobs_during_validation()
    {
        Schedule("Sample", "not a cron", enabled: false);

        var result = new WorkerOptionsValidator().Validate(null, _options);

        Assert.True(result.Succeeded);
    }

    private void Schedule(string name, string cron, bool enabled = true) =>
        _options.Jobs[name] = new JobScheduleOptions { Cron = cron, Enabled = enabled };

    private async Task StartAsync(DatabaseReadiness? readiness = null)
    {
        var services = new ServiceCollection()
            .AddScoped<IScheduledJob>(_ => _job)
            .BuildServiceProvider();
        _service = new SchedulerService(
            services.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(_options),
            readiness ?? _readiness,
            _time,
            NullLogger<SchedulerService>.Instance);
        await _service.StartAsync(Ct);
        await Task.Delay(50, Ct);
    }

    private async Task AdvanceAsync(TimeSpan by)
    {
        // Advance in small steps so the scheduler can register its next timer in between.
        var step = TimeSpan.FromSeconds(1);
        for (var elapsed = TimeSpan.Zero; elapsed < by; elapsed += step)
        {
            _time.Advance(step);
            await Task.Delay(1, Ct);
        }
    }

    /// <summary>Advances fake time second by second until the condition holds, at most <paramref name="max"/>.</summary>
    private async Task AdvanceUntilAsync(Func<bool> condition, TimeSpan max)
    {
        var step = TimeSpan.FromSeconds(1);
        for (var elapsed = TimeSpan.Zero; !condition() && elapsed <= max; elapsed += step)
        {
            _time.Advance(step);
            await WaitUntilAsync(condition, TimeSpan.FromMilliseconds(20));
        }

        Assert.True(condition(), "Condition was not met in time.");
    }

    private static async Task WaitUntilAsync(Func<bool> condition, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (!condition() && DateTime.UtcNow < deadline)
        {
            await Task.Delay(5, Ct);
        }
    }

    public async ValueTask DisposeAsync()
    {
        _job.Block?.TrySetResult();
        if (_service is not null)
        {
            await _service.StopAsync(CancellationToken.None);
            _service.Dispose();
        }
    }

    private sealed class RecordingJob(string name, TimeProvider time) : IScheduledJob
    {
        private int _runs;
        private int _running;
        private int _maxConcurrency;

        public string Name => name;

        public int Runs => Volatile.Read(ref _runs);

        public int MaxConcurrency => Volatile.Read(ref _maxConcurrency);

        public DateTimeOffset? LastRunAt { get; private set; }

        public bool FailNextRun { get; set; }

        public TaskCompletionSource? Block { get; set; }

        public async Task ExecuteAsync(CancellationToken cancellationToken)
        {
            LastRunAt = time.GetUtcNow();
            Interlocked.Increment(ref _runs);
            var running = Interlocked.Increment(ref _running);
            InterlockedMax(ref _maxConcurrency, running);
            try
            {
                if (FailNextRun)
                {
                    FailNextRun = false;
                    throw new InvalidOperationException("Job failed");
                }

                if (Block is not null)
                {
                    await Block.Task.WaitAsync(cancellationToken);
                }
            }
            finally
            {
                Interlocked.Decrement(ref _running);
            }
        }

        private static void InterlockedMax(ref int target, int value)
        {
            int current;
            while ((current = Volatile.Read(ref target)) < value)
            {
                Interlocked.CompareExchange(ref target, value, current);
            }
        }
    }
}
