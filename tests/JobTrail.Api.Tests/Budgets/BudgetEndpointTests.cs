using System.Net;
using System.Net.Http.Json;
using JobTrail.Api.Tests.Infrastructure;
using JobTrail.Application.Budgets;
using JobTrail.Domain.Budgets;

namespace JobTrail.Api.Tests.Budgets;

public sealed class BudgetEndpointTests : IAsyncLifetime
{
    private SignedInApi _api = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => _api = await SignedInApi.StartAsync(Ct);

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task Lists_all_kinds_with_their_daily_limits()
    {
        var response = await GetAsync();

        Assert.Equal(
            [(AiBudgetKind.Scoring, 50), (AiBudgetKind.MailExtraction, 20), (AiBudgetKind.Research, 20)],
            response.Budgets.Select(b => (b.Kind, b.Limit)));
        Assert.All(response.Budgets, b => Assert.Equal(0, b.Used));
    }

    [Fact]
    public async Task Today_can_get_more_calls_or_a_new_limit_per_kind()
    {
        var more = await _api.Client.PostAsJsonAsync("/api/ai-budgets/MailExtraction/more", new AllowMoreInput(10), Ct);
        Assert.Equal(30, Limit(await Read(more), AiBudgetKind.MailExtraction));

        var limit = await _api.Client.PutAsJsonAsync("/api/ai-budgets/Scoring/today-limit", new TodayLimitInput(80), Ct);
        Assert.Equal(80, Limit(await Read(limit), AiBudgetKind.Scoring));

        var now = await GetAsync();
        Assert.Equal((80, 30, 20), (Limit(now, AiBudgetKind.Scoring), Limit(now, AiBudgetKind.MailExtraction), Limit(now, AiBudgetKind.Research)));
    }

    [Theory]
    [InlineData("/api/ai-budgets/Scoring/today-limit", 5000)]
    [InlineData("/api/ai-budgets/Unknown/today-limit", 10)]
    public async Task Invalid_values_are_rejected(string url, int limit)
    {
        var response = await _api.Client.PutAsJsonAsync(url, new TodayLimitInput(limit), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Budgets_require_sign_in()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.Anonymous.GetAsync("/api/ai-budgets", Ct)).StatusCode);
    }

    private static int Limit(AiBudgetsResponse response, AiBudgetKind kind) => response.Budgets.Single(b => b.Kind == kind).Limit;

    private async Task<AiBudgetsResponse> GetAsync() =>
        (await _api.Client.GetFromJsonAsync<AiBudgetsResponse>("/api/ai-budgets", SignedInApi.Json, Ct))!;

    private static async Task<AiBudgetsResponse> Read(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AiBudgetsResponse>(SignedInApi.Json, Ct))!;
    }
}
