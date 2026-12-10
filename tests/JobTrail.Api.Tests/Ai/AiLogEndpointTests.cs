using System.Net;
using JobTrail.Api.Tests.Infrastructure;
using JobTrail.Application.Ai;
using JobTrail.Domain.Ai;
using JobTrail.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace JobTrail.Api.Tests.Ai;

public sealed class AiLogEndpointTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Base = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private SignedInApi _api = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient Client => _api.Client;

    public async ValueTask InitializeAsync() => _api = await SignedInApi.StartAsync(Ct);

    public async ValueTask DisposeAsync() => await _api.DisposeAsync();

    [Fact]
    public async Task Lists_entries_newest_first_with_purposes_and_retention()
    {
        var older = await SeedAsync("capture", Base, succeeded: true);
        var newer = await SeedAsync("matching", Base.AddDays(1), succeeded: false);

        var page = await ListAsync("");

        Assert.Equal([newer, older], page.Items.Select(i => i.Id));
        Assert.Equal((2, 1, AiLogQuery.DefaultPageSize), (page.TotalCount, page.Page, page.PageSize));
        Assert.Equal(["capture", "matching"], page.Purposes);
        Assert.Equal(90, page.RetentionDays);
        var item = page.Items[1];
        Assert.Equal(("capture", "Fake", "fake-model", 1200, 1000, 300, 0.0003m, true, (string?)null),
            (item.Purpose, item.Provider, item.Model, item.DurationMs, item.InputTokens, item.OutputTokens, item.EstimatedCostUsd, item.Succeeded, item.ErrorCode));
        Assert.Equal(AiErrorCodes.ProviderError, page.Items[0].ErrorCode);
    }

    [Fact]
    public async Task Filters_by_purpose_result_and_period()
    {
        var first = await SeedAsync("capture", Base, succeeded: true);
        var second = await SeedAsync("capture", Base.AddDays(1), succeeded: false);
        var third = await SeedAsync("matching", Base.AddDays(2), succeeded: true);

        Assert.Equal([second, first], (await ListAsync("?purpose=capture")).Items.Select(i => i.Id));
        Assert.Equal([third, first], (await ListAsync("?succeeded=true")).Items.Select(i => i.Id));
        Assert.Equal([second], (await ListAsync("?succeeded=false")).Items.Select(i => i.Id));
        var period = await ListAsync($"?from={Uri.EscapeDataString(Base.AddDays(1).ToString("O"))}&to={Uri.EscapeDataString(Base.AddDays(2).ToString("O"))}");
        Assert.Equal([second], period.Items.Select(i => i.Id));
        Assert.Equal(["capture", "matching"], period.Purposes);
    }

    [Fact]
    public async Task Pages_through_the_entries()
    {
        var ids = new List<Guid>();
        for (var i = 0; i < 5; i++)
        {
            ids.Add(await SeedAsync("capture", Base.AddMinutes(i), succeeded: true));
        }

        var page2 = await ListAsync("?page=2&pageSize=2");

        Assert.Equal(5, page2.TotalCount);
        Assert.Equal([ids[2], ids[1]], page2.Items.Select(i => i.Id));
        Assert.Equal(HttpStatusCode.BadRequest, (await Client.GetAsync("/api/ai/log?pageSize=500", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Client.GetAsync("/api/ai/log?page=0", Ct)).StatusCode);
    }

    [Fact]
    public async Task Gets_one_entry_in_full()
    {
        var id = await SeedAsync("capture", Base, succeeded: false);

        var entry = await (await Client.GetAsync($"/api/ai/log/{id}", Ct)).ReadAsync<AiLogEntry>(Ct);

        Assert.Equal(("Extract the posting.", "Posting text", """{"title":"Developer"}"""), (entry.Instructions, entry.Input, entry.Response));
        Assert.Equal((AiErrorCodes.ProviderError, "Overloaded"), (entry.ErrorCode, entry.ErrorMessage));
        Assert.Equal(("JobPosting", id), (entry.RelatedEntityType, entry.RelatedEntityId));
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync($"/api/ai/log/{Guid.NewGuid()}", Ct)).StatusCode);
    }

    [Fact]
    public async Task Log_requires_sign_in()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.Anonymous.GetAsync("/api/ai/log", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.Anonymous.GetAsync($"/api/ai/log/{Guid.NewGuid()}", Ct)).StatusCode);
    }

    /// <summary>Seeds an entry; failed entries are related to a posting whose id equals the entry id (for the test).</summary>
    private async Task<Guid> SeedAsync(string purpose, DateTimeOffset createdAt, bool succeeded)
    {
        using var scope = _api.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JobTrailDbContext>();
        var log = new AiCallLog(new AiCallData(purpose, null, null, "Fake", "fake-model", "Extract the posting.", "Posting text"), createdAt);
        log.Complete(new AiCallOutcome(1200, """{"title":"Developer"}""", null, 1000, 300, 0.0003m,
            succeeded ? null : AiErrorCodes.ProviderError, succeeded ? null : "Overloaded"));
        if (!succeeded)
        {
            log.RelateTo("JobPosting", log.Id);
        }

        db.AiCallLogs.Add(log);
        await db.SaveChangesAsync(Ct);
        return log.Id;
    }

    private async Task<AiLogPage> ListAsync(string query) =>
        await (await Client.GetAsync($"/api/ai/log{query}", Ct)).ReadAsync<AiLogPage>(Ct);
}
