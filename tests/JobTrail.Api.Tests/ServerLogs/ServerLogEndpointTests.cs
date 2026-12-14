using System.Net;
using JobTrail.Api.Tests.Infrastructure;
using JobTrail.Application.ServerLogs;
using JobTrail.Domain.ServerLogs;
using JobTrail.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace JobTrail.Api.Tests.ServerLogs;

public sealed class ServerLogEndpointTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Base = new(2026, 12, 14, 8, 0, 0, TimeSpan.Zero);

    private SignedInApi _api = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient Client => _api.Client;

    public async ValueTask InitializeAsync()
    {
        _api = await SignedInApi.StartAsync(Ct);
        await ClearAsync();
    }

    public async ValueTask DisposeAsync() => await _api.DisposeAsync();

    [Fact]
    public async Task A_warning_logged_in_the_app_reaches_the_log()
    {
        var logger = _api.Factory.Services.GetRequiredService<ILoggerFactory>().CreateLogger("JobTrail.Tests.Probe");
#pragma warning disable CA1848, CA2254 // A plain call is the point of this test.
        logger.LogWarning("Probe {Number}", 42);
#pragma warning restore CA1848, CA2254

        var page = await WaitForAsync("?category=JobTrail.Tests.Probe");

        var item = Assert.Single(page.Items);
        Assert.Equal((ServerLogLevel.Warning, ServerLogSource.App, "Probe 42", "Probe {Number}"), (item.Level, item.Source, item.Message, item.Template));
        Assert.Equal("42", item.Properties!["Number"]);
    }

    [Fact]
    public async Task Lists_newest_first_and_filters_by_level_source_and_category()
    {
        await SeedAsync(
            Entry(Base, ServerLogLevel.Warning, ServerLogSource.App, "A"),
            Entry(Base.AddMinutes(1), ServerLogLevel.Error, ServerLogSource.Worker, "B"),
            Entry(Base.AddMinutes(2), ServerLogLevel.Critical, ServerLogSource.App, "B"));

        var all = await ListAsync("");
        Assert.Equal(["B", "B", "A"], all.Items.Select(i => i.Category));
        Assert.Equal([ServerLogLevel.Critical, ServerLogLevel.Error, ServerLogLevel.Warning], all.Items.Select(i => i.Level));
        Assert.Equal(["A", "B"], all.Categories);
        Assert.Equal((14, 5000), (all.RetentionDays, all.MaxEntries));

        Assert.Equal([ServerLogLevel.Critical, ServerLogLevel.Error], (await ListAsync("?minLevel=Error")).Items.Select(i => i.Level));
        Assert.Equal([ServerLogLevel.Error], (await ListAsync("?source=Worker")).Items.Select(i => i.Level));
        Assert.Equal(1, (await ListAsync("?category=A")).TotalCount);
        Assert.Equal(HttpStatusCode.BadRequest, (await Client.GetAsync("/api/server-log?pageSize=500", Ct)).StatusCode);
    }

    [Fact]
    public async Task Deletes_all_entries()
    {
        await SeedAsync(Entry(Base, ServerLogLevel.Warning, ServerLogSource.App, "A"));

        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync("/api/server-log", Ct)).StatusCode);

        Assert.DoesNotContain((await ListAsync("")).Items, i => i.Category == "A");
    }

    [Fact]
    public async Task Log_requires_sign_in() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.Anonymous.GetAsync("/api/server-log", Ct)).StatusCode);

    private static ServerLogEntry Entry(DateTimeOffset at, ServerLogLevel level, ServerLogSource source, string category) =>
        new(at, level, source, category, "Message", null, null, null);

    private async Task SeedAsync(params ServerLogEntry[] entries)
    {
        using var scope = _api.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JobTrailDbContext>();
        db.ServerLogEntries.AddRange(entries);
        await db.SaveChangesAsync(Ct);
    }

    private async Task ClearAsync()
    {
        using var scope = _api.Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<JobTrailDbContext>().ServerLogEntries.ExecuteDeleteAsync(Ct);
    }

    private async Task<ServerLogPage> WaitForAsync(string query)
    {
        for (var i = 0; i < 50; i++)
        {
            var page = await ListAsync(query);
            if (page.TotalCount > 0)
            {
                return page;
            }

            await Task.Delay(100, Ct);
        }

        throw new TimeoutException("The entry was not saved.");
    }

    private async Task<ServerLogPage> ListAsync(string query) =>
        await (await Client.GetAsync($"/api/server-log{query}", Ct)).ReadAsync<ServerLogPage>(Ct);
}
