using System.Net;
using System.Net.Http.Json;
using JobTrail.Api.Tests.Infrastructure;
using JobTrail.Application.Scoring;

namespace JobTrail.Api.Tests.Scoring;

public sealed class ScoringEndpointTests : IAsyncLifetime
{
    private SignedInApi _api = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => _api = await SignedInApi.StartAsync(Ct);

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task Today_can_get_more_calls_or_a_new_limit()
    {
        var status = await _api.Client.GetFromJsonAsync<ScoringStatus>("/api/scoring", SignedInApi.Json, Ct);
        Assert.Equal((50, 50, 0, 0), (status!.Limit, status.DailyLimit, status.Used, status.Waiting));

        var more = await _api.Client.PostAsJsonAsync("/api/scoring/more", new ScoreMoreInput(10), Ct);
        Assert.Equal(60, (await more.Content.ReadFromJsonAsync<ScoringStatus>(SignedInApi.Json, Ct))!.Limit);

        var limit = await _api.Client.PutAsJsonAsync("/api/scoring/today-limit", new TodayLimitInput(80), Ct);
        Assert.Equal(80, (await limit.Content.ReadFromJsonAsync<ScoringStatus>(SignedInApi.Json, Ct))!.Limit);
        Assert.Equal(80, (await _api.Client.GetFromJsonAsync<ScoringStatus>("/api/scoring", SignedInApi.Json, Ct))!.Limit);
    }

    [Fact]
    public async Task Invalid_values_are_rejected()
    {
        var response = await _api.Client.PutAsJsonAsync("/api/scoring/today-limit", new TodayLimitInput(5000), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Scoring_requires_sign_in()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.Anonymous.GetAsync("/api/scoring", Ct)).StatusCode);
    }
}
