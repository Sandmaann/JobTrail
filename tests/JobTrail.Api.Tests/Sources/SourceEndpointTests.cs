using System.Net;
using JobTrail.Api.Tests.Infrastructure;
using JobTrail.Application.Sources;
using Microsoft.Extensions.DependencyInjection;

namespace JobTrail.Api.Tests.Sources;

public sealed class SourceEndpointTests : IAsyncLifetime
{
    private SignedInApi _api = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => _api = await SignedInApi.StartAsync(Ct);

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task Runs_are_empty_before_the_first_fetch()
    {
        var runs = await (await _api.Client.GetAsync("/api/sources/runs", Ct)).ReadAsync<List<FetchRunSummary>>(Ct);

        Assert.Empty(runs);
    }

    [Fact]
    public void Both_job_sources_are_registered()
    {
        var providers = _api.Factory.Services.CreateScope().ServiceProvider.GetServices<IJobSourceProvider>();

        Assert.Equal(["Bundesagentur", "Adzuna"], providers.Select(p => p.Name));
    }

    [Fact]
    public async Task Runs_require_sign_in()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.Anonymous.GetAsync("/api/sources/runs", Ct)).StatusCode);
    }
}
