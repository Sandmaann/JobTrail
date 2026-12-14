using JobTrail.Domain.ServerLogs;
using JobTrail.Infrastructure.Logging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace JobTrail.Api.Tests.ServerLogs;

public sealed partial class DatabaseLoggerProviderTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);

    private readonly ServerLogQueue _queue = new();
    private readonly DatabaseLoggerProvider _provider;

    public DatabaseLoggerProviderTests() => _provider = new DatabaseLoggerProvider(_queue, new FakeTimeProvider(Now), ServerLogSource.Worker);

    [Fact]
    public void Keeps_warnings_and_worse_with_template_fields_and_exception()
    {
        var logger = _provider.CreateLogger("JobTrail.Worker.Jobs.FetchPostingsJob");

        LogInfo(logger, "Bundesagentur");
        LogFailed(logger, new InvalidOperationException("Boom"), "Bundesagentur", 3);
        LogCritical(logger);

        var entries = Drain();
        Assert.Equal([ServerLogLevel.Error, ServerLogLevel.Critical], entries.Select(e => e.Level));
        var failed = entries[0];
        Assert.Equal((Now, ServerLogSource.Worker, "JobTrail.Worker.Jobs.FetchPostingsJob"), (failed.CreatedAt, failed.Source, failed.Category));
        Assert.Equal("Fetch from Bundesagentur failed after 3 attempts", failed.Message);
        Assert.Equal("Fetch from {Source} failed after {Attempts} attempts", failed.Template);
        Assert.Equal("""{"Source":"Bundesagentur","Attempts":"3"}""", failed.Properties);
        Assert.StartsWith("System.InvalidOperationException: Boom", failed.Exception, StringComparison.Ordinal);
    }

    [Fact]
    public void Plain_warnings_are_kept_too()
    {
        _provider.CreateLogger("Some.Category").LogWarning("Disk almost full");

        var entry = Assert.Single(Drain());
        Assert.Equal((ServerLogLevel.Warning, "Disk almost full", "Disk almost full"), (entry.Level, entry.Message, entry.Template));
        Assert.Null(entry.Properties);
    }

    [Theory]
    [InlineData("Microsoft.EntityFrameworkCore.Database.Command")]
    [InlineData("JobTrail.Infrastructure.Logging.ServerLogWriter")]
    public void Ignores_entity_framework_and_its_own_categories(string category)
    {
        _provider.CreateLogger(category).LogError("Saving failed");

        Assert.Empty(Drain());
    }

    [Fact]
    public void Drops_entries_when_the_queue_is_full_instead_of_blocking()
    {
        var logger = _provider.CreateLogger("Some.Category");
        for (var i = 0; i < ServerLogQueue.Capacity + 50; i++)
        {
            logger.LogWarning("Warning");
        }

        Assert.Equal(ServerLogQueue.Capacity, Drain().Count);
    }

    public void Dispose() => _provider.Dispose();

    private List<ServerLogEntry> Drain()
    {
        var entries = new List<ServerLogEntry>();
        while (_queue.Reader.TryRead(out var entry))
        {
            entries.Add(entry);
        }

        return entries;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Fetching from {Source}")]
    private static partial void LogInfo(ILogger logger, string source);

    [LoggerMessage(Level = LogLevel.Error, Message = "Fetch from {Source} failed after {Attempts} attempts")]
    private static partial void LogFailed(ILogger logger, Exception exception, string source, int attempts);

    [LoggerMessage(Level = LogLevel.Critical, Message = "Out of memory")]
    private static partial void LogCritical(ILogger logger);
}
