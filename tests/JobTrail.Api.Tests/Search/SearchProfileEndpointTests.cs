using System.Net;
using System.Net.Http.Json;
using JobTrail.Api.Tests.Infrastructure;
using JobTrail.Application.Activity;
using JobTrail.Application.Search;
using JobTrail.Domain.Activity;

namespace JobTrail.Api.Tests.Search;

public sealed class SearchProfileEndpointTests : IAsyncLifetime
{
    private SignedInApi _api = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient Client => _api.Client;

    public async ValueTask InitializeAsync() => _api = await SignedInApi.StartAsync(Ct);

    public async ValueTask DisposeAsync() => await _api.DisposeAsync();

    [Fact]
    public async Task Profile_is_empty_until_saved()
    {
        var profile = await GetAsync();

        Assert.Empty(profile.SearchTerms);
        Assert.Null(profile.Location);
        Assert.Null(profile.Profile);
    }

    [Fact]
    public async Task Saved_profile_is_returned_and_can_be_changed()
    {
        var input = new SearchProfileDto(["Backend Developer", " .NET "], "Example City", 30, ["C#"], ["Praktikum"], "Five years of C#.");

        var saved = await PutAsync(input);
        var changed = await PutAsync(input with { RadiusKm = 50, SearchTerms = ["Backend Developer"] });

        Assert.Equal(["Backend Developer", ".NET"], saved.SearchTerms);
        Assert.Equal(50, changed.RadiusKm);
        Assert.Equal(["Backend Developer"], changed.SearchTerms);
        var loaded = await GetAsync();
        Assert.Equal(("Example City", 50, "Five years of C#."), (loaded.Location, loaded.RadiusKm, loaded.Profile));
        Assert.Equal(["Praktikum"], loaded.ExcludedWords);
    }

    [Fact]
    public async Task Invalid_radius_is_a_bad_request()
    {
        var response = await Client.PutAsJsonAsync("/api/search-profile", new SearchProfileDto([], null, 500, [], [], null), SignedInApi.Json, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Changes_are_recorded_in_the_activity_log()
    {
        await PutAsync(new SearchProfileDto(["Backend Developer"], null, null, [], [], null));
        await PutAsync(new SearchProfileDto(["Backend Developer", "Data Engineer"], null, 25, [], [], null));

        var page = await (await Client.GetAsync("/api/activity", Ct)).ReadAsync<ActivityPage>(Ct);

        var entries = page.Items.Where(i => i.Area == ActivityArea.SearchProfile).ToList();
        Assert.Equal([ActivityAction.Changed, ActivityAction.Created], entries.Select(e => e.Action));
        Assert.Contains(new ActivityChange("SearchTerms", "Backend Developer", "Backend Developer, Data Engineer"), entries[0].Changes);
        Assert.Contains(new ActivityChange("RadiusKm", null, "25"), entries[0].Changes);
    }

    [Fact]
    public async Task Profile_requires_sign_in()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.Anonymous.GetAsync("/api/search-profile", Ct)).StatusCode);
    }

    private async Task<SearchProfileDto> GetAsync() =>
        await (await Client.GetAsync("/api/search-profile", Ct)).ReadAsync<SearchProfileDto>(Ct);

    private async Task<SearchProfileDto> PutAsync(SearchProfileDto input) =>
        await (await Client.PutAsJsonAsync("/api/search-profile", input, SignedInApi.Json, Ct)).ReadAsync<SearchProfileDto>(Ct);
}
