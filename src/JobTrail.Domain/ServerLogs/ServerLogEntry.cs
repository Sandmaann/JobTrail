using JobTrail.Domain.Common;

namespace JobTrail.Domain.ServerLogs;

/// <summary>How serious a server log entry is. Only warnings and worse are kept.</summary>
public enum ServerLogLevel
{
    Warning = 0,
    Error = 1,
    Critical = 2,
}

/// <summary>Which process wrote a server log entry.</summary>
public enum ServerLogSource
{
    App = 0,
    Worker = 1,
}

/// <summary>
/// A warning or error of the app or the worker, so problems on the server can be seen without <c>docker logs</c>.
/// Texts are cut to fixed lengths; old entries are deleted after a retention period.
/// </summary>
public sealed class ServerLogEntry : Entity
{
    public const int MaxCategoryLength = 300;
    public const int MaxMessageLength = 4_000;
    public const int MaxPropertiesLength = 4_000;
    public const int MaxExceptionLength = 16_000;

    public ServerLogEntry(
        DateTimeOffset createdAt,
        ServerLogLevel level,
        ServerLogSource source,
        string category,
        string message,
        string? template,
        string? properties,
        string? exception)
    {
        CreatedAt = createdAt;
        Level = level;
        Source = source;
        Category = Cut(Guard.Required(category, "Category"), MaxCategoryLength);
        Message = Cut(message ?? string.Empty, MaxMessageLength);
        Template = Guard.Optional(template) is { } t ? Cut(t, MaxMessageLength) : null;
        Properties = Guard.Optional(properties) is { } p ? Cut(p, MaxPropertiesLength) : null;
        Exception = Guard.Optional(exception) is { } e ? Cut(e, MaxExceptionLength) : null;
    }

    private ServerLogEntry()
    {
    }

    public DateTimeOffset CreatedAt { get; private set; }

    public ServerLogLevel Level { get; private set; }

    public ServerLogSource Source { get; private set; }

    /// <summary>Logger category, usually the class that logged, e.g. <c>JobTrail.Worker.Jobs.FetchPostingsJob</c>.</summary>
    public string Category { get; private set; } = string.Empty;

    /// <summary>The message with its values filled in.</summary>
    public string Message { get; private set; } = string.Empty;

    /// <summary>The message template with placeholders, e.g. <c>Fetch from {Source} failed</c>; groups equal messages.</summary>
    public string? Template { get; private set; }

    /// <summary>The placeholder values as a JSON object of strings.</summary>
    public string? Properties { get; private set; }

    /// <summary>Exception type, message and stack trace, if one was logged.</summary>
    public string? Exception { get; private set; }

    private static string Cut(string value, int max) => value.Length <= max ? value : value[..(max - 1)] + "…";
}
