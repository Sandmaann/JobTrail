using JobTrail.Domain.Common;
using JobTrail.Domain.ServerLogs;

namespace JobTrail.Domain.Tests.ServerLogs;

public sealed class ServerLogEntryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Keeps_the_fields_and_drops_empty_optional_texts()
    {
        var entry = new ServerLogEntry(Now, ServerLogLevel.Error, ServerLogSource.Worker, "JobTrail.Worker.Jobs.X", "Failed", "Failed", " ", null);

        Assert.Equal((Now, ServerLogLevel.Error, ServerLogSource.Worker, "JobTrail.Worker.Jobs.X", "Failed", "Failed"),
            (entry.CreatedAt, entry.Level, entry.Source, entry.Category, entry.Message, entry.Template));
        Assert.Null(entry.Properties);
        Assert.Null(entry.Exception);
    }

    [Fact]
    public void Cuts_long_texts()
    {
        var entry = new ServerLogEntry(
            Now, ServerLogLevel.Warning, ServerLogSource.App, "c", new string('m', 10_000), null, null, new string('e', 20_000));

        Assert.Equal(ServerLogEntry.MaxMessageLength, entry.Message.Length);
        Assert.EndsWith("…", entry.Message, StringComparison.Ordinal);
        Assert.Equal(ServerLogEntry.MaxExceptionLength, entry.Exception!.Length);
    }

    [Fact]
    public void Requires_a_category() =>
        Assert.Throws<DomainException>(() => new ServerLogEntry(Now, ServerLogLevel.Warning, ServerLogSource.App, " ", "m", null, null, null));
}
