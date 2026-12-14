using System.Globalization;
using System.Text.Json;
using System.Threading.Channels;
using JobTrail.Domain.ServerLogs;
using Microsoft.Extensions.Logging;

namespace JobTrail.Infrastructure.Logging;

/// <summary>
/// Entries waiting to be saved. Bounded: when the writer cannot keep up, new entries are dropped, so logging never
/// blocks and never grows memory.
/// </summary>
internal sealed class ServerLogQueue
{
    public const int Capacity = 1_000;

    private readonly Channel<ServerLogEntry> _channel = Channel.CreateBounded<ServerLogEntry>(
        new BoundedChannelOptions(Capacity) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true });

    public ChannelReader<ServerLogEntry> Reader => _channel.Reader;

    public void Add(ServerLogEntry entry) => _channel.Writer.TryWrite(entry);
}

/// <summary>
/// Puts warnings and errors into the <see cref="ServerLogQueue"/>. Entity Framework and the logging code itself are
/// left out, so a failing save cannot log about itself in a loop.
/// </summary>
internal sealed class DatabaseLoggerProvider(ServerLogQueue queue, TimeProvider timeProvider, ServerLogSource source) : ILoggerProvider
{
    private static readonly string[] IgnoredPrefixes = ["Microsoft.EntityFrameworkCore", typeof(DatabaseLoggerProvider).Namespace!];

    public ILogger CreateLogger(string categoryName) =>
        IgnoredPrefixes.Any(p => categoryName.StartsWith(p, StringComparison.Ordinal))
            ? Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance
            : new DatabaseLogger(categoryName, this);

    public void Dispose()
    {
    }

    internal void Write<TState>(string category, LogLevel logLevel, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        var level = logLevel switch
        {
            LogLevel.Warning => ServerLogLevel.Warning,
            LogLevel.Error => ServerLogLevel.Error,
            _ => ServerLogLevel.Critical,
        };

        string? template = null;
        Dictionary<string, string?>? properties = null;
        if (state is IReadOnlyList<KeyValuePair<string, object?>> values)
        {
            foreach (var (key, value) in values)
            {
                if (key == "{OriginalFormat}")
                {
                    template = value as string;
                }
                else
                {
                    properties ??= [];
                    properties[key] = Convert.ToString(value, CultureInfo.InvariantCulture);
                }
            }
        }

        queue.Add(new ServerLogEntry(
            timeProvider.GetUtcNow(),
            level,
            source,
            category,
            formatter(state, exception),
            template,
            properties is null ? null : JsonSerializer.Serialize(properties),
            exception?.ToString()));
    }

    private sealed class DatabaseLogger(string category, DatabaseLoggerProvider provider) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel is >= LogLevel.Warning and < LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
            {
                provider.Write(category, logLevel, state, exception, formatter);
            }
        }
    }
}
