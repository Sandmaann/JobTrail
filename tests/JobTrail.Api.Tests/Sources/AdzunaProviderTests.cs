using System.Net;
using System.Text;
using JobTrail.Domain.Search;
using JobTrail.Infrastructure.Sources.Adzuna;
using Microsoft.Extensions.Options;

namespace JobTrail.Api.Tests.Sources;

/// <summary>The Adzuna provider against a fake HTTP handler with invented sample data.</summary>
public sealed class AdzunaProviderTests
{
    private static readonly SearchProfile Profile = new(new SearchProfileDetails(["Backend Developer"], "Example City", 30, [], [], null));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Searches_with_the_profile_and_maps_the_results()
    {
        var handler = new FakeHandler(_ => Json(Search(1, Item("4711", "<strong>Backend</strong> Developer (m/w/d)", "Muster GmbH",
            salary: "\"salary_min\":55000,\"salary_max\":65000,\"salary_is_predicted\":\"0\""))));

        var postings = await Provider(handler).FetchAsync(Profile, Ct);

        var uri = Assert.Single(handler.Requests).RequestUri!;
        Assert.StartsWith("https://adzuna.example.com/jobs/de/search/1?", uri.ToString());
        Assert.Contains("app_id=id-1", uri.Query);
        Assert.Contains("app_key=key-1", uri.Query);
        Assert.Contains("what=Backend%20Developer", uri.Query);
        Assert.Contains("where=Example%20City", uri.Query);
        Assert.Contains("distance=30", uri.Query);
        Assert.Contains("max_days_old=14", uri.Query);

        var posting = Assert.Single(postings);
        Assert.Equal(
            ("4711", "Backend Developer (m/w/d)", "Muster GmbH", "https://www.adzuna.de/land/ad/4711", "Example City", "55.000 € – 65.000 €", "Build useful things …"),
            (posting.ExternalId, posting.Title, posting.CompanyName, posting.Url, posting.Location, posting.Salary, posting.Description));
        Assert.Contains("\"redirect_url\"", posting.RawData);
        Assert.True(posting.NeedsResearch);
    }

    [Theory]
    [InlineData("\"salary_min\":50000,\"salary_max\":50000,\"salary_is_predicted\":0", "50.000 €")]
    [InlineData("\"salary_min\":50000,\"salary_is_predicted\":\"1\"", null)]
    [InlineData("\"salary_is_predicted\":0", null)]
    public async Task Only_advertised_salaries_are_kept(string salary, string? expected)
    {
        var handler = new FakeHandler(_ => Json(Search(1, Item("1", "Developer", "Muster GmbH", salary))));

        var posting = Assert.Single(await Provider(handler).FetchAsync(Profile, Ct));

        Assert.Equal(expected, posting.Salary);
    }

    [Fact]
    public async Task Pages_until_all_results_or_the_limit_are_read()
    {
        HttpResponseMessage Respond(HttpRequestMessage request) => request.RequestUri!.AbsolutePath.EndsWith("/1", StringComparison.Ordinal)
            ? Json(Search(60, Enumerable.Range(1, 50).Select(i => Item($"{i}", "Developer", "Muster GmbH")).ToArray()))
            : Json(Search(60, Enumerable.Range(51, 10).Select(i => Item($"{i}", "Developer", "Muster GmbH")).ToArray()));
        var handler = new FakeHandler(Respond);

        var all = await Provider(handler).FetchAsync(Profile, Ct);
        var limited = await Provider(new FakeHandler(Respond), o => o.MaxResultsPerTerm = 20).FetchAsync(Profile, Ct);

        Assert.Equal(60, all.Count);
        Assert.Equal(2, handler.Requests.Count);
        Assert.Equal(20, limited.Count);
    }

    [Fact]
    public async Task Incomplete_results_are_skipped()
    {
        var handler = new FakeHandler(_ => Json(Search(2, Item("1", "Developer", null), Item("2", "Developer", "Muster GmbH"))));

        Assert.Equal("2", Assert.Single(await Provider(handler).FetchAsync(Profile, Ct)).ExternalId);
    }

    [Fact]
    public async Task Error_status_fails_without_the_key_in_the_message()
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized));

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => Provider(handler).FetchAsync(Profile, Ct));

        Assert.Equal("Adzuna answered 401.", error.Message);
    }

    [Theory]
    [InlineData(null, "key-1")]
    [InlineData("id-1", " ")]
    public void Source_is_off_without_id_and_key(string? appId, string appKey)
    {
        var provider = Provider(new FakeHandler(_ => Json("{}")), o => (o.AppId, o.AppKey) = (appId, appKey));

        Assert.False(provider.IsEnabled);
    }

    [Fact]
    public void Source_can_be_switched_off()
    {
        Assert.False(Provider(new FakeHandler(_ => Json("{}")), o => o.Enabled = false).IsEnabled);
        Assert.True(Provider(new FakeHandler(_ => Json("{}"))).IsEnabled);
    }

    private static AdzunaProvider Provider(FakeHandler handler, Action<AdzunaOptions>? configure = null)
    {
        var options = new AdzunaOptions
        {
            AppId = "id-1",
            AppKey = "key-1",
            BaseUrl = "https://adzuna.example.com/jobs/de",
            DelayMilliseconds = 0,
        };
        configure?.Invoke(options);
        return new AdzunaProvider(new HttpClient(handler), Options.Create(options), TimeProvider.System);
    }

    private static string Item(string id, string title, string? company, string salary = "\"salary_is_predicted\":0") =>
        $$"""
        {"id":"{{id}}","title":"{{title}}","description":"Build useful things &hellip;",
         "redirect_url":"https://www.adzuna.de/land/ad/{{id}}",{{(company is null ? "" : $"\"company\":{{\"display_name\":\"{company}\"}},")}}
         "location":{"display_name":"Example City","area":["Deutschland","Example City"]},{{salary}}}
        """;

    private static string Search(int count, params string[] items) =>
        $$"""{"results":[{{string.Join(',', items)}}],"count":{{count}}}""";

    private static HttpResponseMessage Json(string body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(respond(request));
        }
    }
}
