using System.Net;
using System.Text;
using JobTrail.Application.Sources;
using JobTrail.Domain.Search;
using JobTrail.Infrastructure.Sources.Bundesagentur;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace JobTrail.Api.Tests.Sources;

/// <summary>The Bundesagentur provider against a fake HTTP handler with invented sample data.</summary>
public sealed class BundesagenturProviderTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly SearchProfile Profile = new(new SearchProfileDetails(["Backend Developer"], "Example City", 30, [], [], null));

    [Fact]
    public async Task Searches_with_the_profile_and_maps_the_results()
    {
        var handler = new FakeHandler(_ => Json(Search(1, Item("10001-EX-1-S", "Backend Developer (m/w/d)", "Muster GmbH", "https://careers.example.com/1"))));

        var postings = await Provider(handler).FetchAsync(Profile, Ct);

        var request = Assert.Single(handler.Requests);
        Assert.Equal("jobboerse-jobsuche", request.Headers.GetValues("X-API-Key").Single());
        Assert.StartsWith("https://ba.example.com/jobsuche-service/pc/v6/jobs?", request.RequestUri!.ToString());
        Assert.Contains("was=Backend%20Developer", request.RequestUri.Query);
        Assert.Contains("wo=Example%20City", request.RequestUri.Query);
        Assert.Contains("umkreis=30", request.RequestUri.Query);
        Assert.Contains("veroeffentlichtseit=14", request.RequestUri.Query);
        Assert.Contains("angebotsart=1", request.RequestUri.Query);

        var posting = Assert.Single(postings);
        Assert.Equal(
            ("10001-EX-1-S", "Backend Developer (m/w/d)", "Muster GmbH", "https://careers.example.com/1", "10115 Example City", "Homeoffice möglich", (double?)3),
            (posting.ExternalId, posting.Title, posting.CompanyName, posting.Url, posting.Location, posting.Remote, posting.DistanceKm));
        Assert.Contains("\"breite\":52.5", posting.RawData);
    }

    [Fact]
    public async Task Without_external_link_the_Bundesagentur_page_is_used()
    {
        var handler = new FakeHandler(_ => Json(Search(1, Item("10001-EX-2-S", "Tester", "Muster GmbH", null))));

        var posting = Assert.Single(await Provider(handler).FetchAsync(Profile, Ct));

        Assert.Equal("https://www.arbeitsagentur.de/jobsuche/jobdetail/10001-EX-2-S", posting.Url);
    }

    [Fact]
    public async Task Pages_until_all_results_or_the_limit_are_read()
    {
        var handler = new FakeHandler(request => request.RequestUri!.Query.Contains("page=1")
            ? Json(Search(30, Enumerable.Range(1, 25).Select(i => Item($"id-{i}", "Developer", "Muster GmbH", null)).ToArray()))
            : Json(Search(30, Enumerable.Range(26, 5).Select(i => Item($"id-{i}", "Developer", "Muster GmbH", null)).ToArray())));

        var all = await Provider(handler).FetchAsync(Profile, Ct);
        var limited = await Provider(new FakeHandler(handler.Respond), o => o.MaxResultsPerTerm = 10).FetchAsync(Profile, Ct);

        Assert.Equal(30, all.Count);
        Assert.Equal(2, handler.Requests.Count);
        Assert.Equal(10, limited.Count);
    }

    [Fact]
    public async Task Every_search_term_is_one_search_and_location_is_optional()
    {
        var handler = new FakeHandler(_ => Json(Search(0)));
        var profile = new SearchProfile(new SearchProfileDetails(["Backend Developer", "Data Engineer"], null, 30, [], [], null));

        await Provider(handler).FetchAsync(profile, Ct);

        Assert.Equal(2, handler.Requests.Count);
        Assert.All(handler.Requests, r => Assert.DoesNotContain("wo=", r.RequestUri!.Query));
        Assert.Contains("was=Data%20Engineer", handler.Requests[1].RequestUri!.Query);
    }

    [Fact]
    public async Task Incomplete_results_are_skipped()
    {
        var handler = new FakeHandler(_ => Json(Search(2, Item("id-1", "Developer", null, null), Item("id-2", "Developer", "Muster GmbH", null))));

        var postings = await Provider(handler).FetchAsync(Profile, Ct);

        Assert.Equal("id-2", Assert.Single(postings).ExternalId);
    }

    [Fact]
    public async Task Error_status_fails_the_fetch()
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.Forbidden));

        await Assert.ThrowsAsync<HttpRequestException>(() => Provider(handler).FetchAsync(Profile, Ct));
    }

    [Fact]
    public async Task Details_add_the_full_description()
    {
        var handler = new FakeHandler(_ => Json("""{"referenznummer":"10001-EX-1-S","stellenangebotsBeschreibung":" Build useful things. "}"""));
        var posting = new SourcePosting("10001-EX-1-S", "Developer", "Muster GmbH");

        var completed = await Provider(handler).LoadDetailsAsync(posting, Ct);

        var expectedId = Convert.ToBase64String(Encoding.UTF8.GetBytes("10001-EX-1-S"));
        Assert.EndsWith($"/pc/v4/jobdetails/{Uri.EscapeDataString(expectedId)}", Assert.Single(handler.Requests).RequestUri!.AbsoluteUri);
        Assert.Equal("Build useful things.", completed.Description);
        Assert.Contains("stellenangebotsBeschreibung", completed.RawData);
    }

    [Fact]
    public async Task Failing_details_keep_the_short_posting()
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.Forbidden));
        var posting = new SourcePosting("10001-EX-1-S", "Developer", "Muster GmbH");

        Assert.Same(posting, await Provider(handler).LoadDetailsAsync(posting, Ct));
    }

    [Fact]
    public async Task Details_can_be_switched_off()
    {
        var handler = new FakeHandler(_ => Json("{}"));
        var posting = new SourcePosting("10001-EX-1-S", "Developer", "Muster GmbH");

        await Provider(handler, o => o.LoadDetails = false).LoadDetailsAsync(posting, Ct);

        Assert.Empty(handler.Requests);
    }

    private static BundesagenturProvider Provider(FakeHandler handler, Action<BundesagenturOptions>? configure = null)
    {
        var options = new BundesagenturOptions { BaseUrl = "https://ba.example.com/jobsuche-service", DelayMilliseconds = 0 };
        configure?.Invoke(options);
        return new BundesagenturProvider(new HttpClient(handler), Options.Create(options), TimeProvider.System, NullLogger<BundesagenturProvider>.Instance);
    }

    private static string Item(string id, string title, string? company, string? url) =>
        $$"""
        {"referenznummer":"{{id}}","stellenangebotsTitel":"{{title}}",{{(company is null ? "" : $"\"firma\":\"{company}\",")}}
         {{(url is null ? "" : $"\"externeURL\":\"{url}\",")}}"homeofficemoeglich":true,"entfernung":3,
         "stellenlokationen":[{"adresse":{"plz":"10115","ort":"Example City"},"breite":52.5,"laenge":13.4}]}
        """;

    private static string Search(int total, params string[] items) =>
        $$"""{"ergebnisliste":[{{string.Join(',', items)}}],"maxErgebnisse":{{total}},"page":1,"size":25}""";

    private static HttpResponseMessage Json(string body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public Func<HttpRequestMessage, HttpResponseMessage> Respond => respond;

        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(respond(request));
        }
    }
}
