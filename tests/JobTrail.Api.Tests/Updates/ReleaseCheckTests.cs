using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using JobTrail.Api.Health;
using JobTrail.Api.Tests.Infrastructure;
using JobTrail.Api.Updates;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace JobTrail.Api.Tests.Updates;

public sealed class ReleaseCheckTests
{
    private const string Release = """
        {
          "tag_name": "v1.2.3",
          "html_url": "https://github.com/Sandmaann/JobTrail/releases/tag/v1.2.3",
          "published_at": "2026-12-20T10:00:00Z"
        }
        """;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Reads_the_latest_release_and_asks_again_only_after_a_day()
    {
        var handler = new FakeHandler(_ => Json(Release));
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero));
        using var check = Check(handler, time);

        var latest = await check.GetLatestAsync(Ct);
        await check.GetLatestAsync(Ct);

        Assert.Equal(new LatestRelease("1.2.3", "https://github.com/Sandmaann/JobTrail/releases/tag/v1.2.3",
            new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero)), latest);
        Assert.Equal(1, handler.Requests);
        Assert.Equal(GitHubReleaseCheck.LatestReleaseUri, handler.LastUri);

        time.Advance(GitHubReleaseCheck.Interval);
        await check.GetLatestAsync(Ct);
        Assert.Equal(2, handler.Requests);
    }

    [Fact]
    public async Task Asks_nothing_when_switched_off()
    {
        var handler = new FakeHandler(_ => Json(Release));
        using var check = Check(handler, new FakeTimeProvider(), enabled: false);

        Assert.Null(await check.GetLatestAsync(Ct));
        Assert.Equal(0, handler.Requests);
    }

    [Fact]
    public async Task A_failure_returns_nothing_and_is_retried_after_an_hour()
    {
        var fail = true;
        var handler = new FakeHandler(_ => fail ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) : Json(Release));
        var time = new FakeTimeProvider();
        using var check = Check(handler, time);

        Assert.Null(await check.GetLatestAsync(Ct));
        Assert.Null(await check.GetLatestAsync(Ct));
        Assert.Equal(1, handler.Requests);

        fail = false;
        time.Advance(GitHubReleaseCheck.RetryInterval);
        Assert.Equal("1.2.3", (await check.GetLatestAsync(Ct))?.Version);
    }

    [Fact]
    public async Task A_failure_after_a_success_keeps_the_known_release()
    {
        var fail = false;
        var handler = new FakeHandler(_ => fail ? throw new HttpRequestException("offline") : Json(Release));
        var time = new FakeTimeProvider();
        using var check = Check(handler, time);
        await check.GetLatestAsync(Ct);

        fail = true;
        time.Advance(GitHubReleaseCheck.Interval);

        Assert.Equal("1.2.3", (await check.GetLatestAsync(Ct))?.Version);
    }

    [Theory]
    [InlineData("""{ "tag_name": "nightly", "html_url": "https://github.com/Sandmaann/JobTrail/releases/tag/nightly" }""")]
    [InlineData("""{ "tag_name": "v1.2.3", "html_url": "https://example.org/releases/v1.2.3" }""")]
    [InlineData("""{ "message": "Not Found" }""")]
    public void Refuses_releases_without_a_version_or_a_JobTrail_page(string json)
    {
        using var document = JsonDocument.Parse(json);

        Assert.Throws<InvalidDataException>(() => GitHubReleaseCheck.Parse(document.RootElement));
    }

    [Theory]
    [InlineData("0.9.3", "0.9.2", true)]
    [InlineData("0.10.0", "0.9.9", true)]
    [InlineData("1.0.0", "0.9.2", true)]
    [InlineData("0.9.2", "0.9.2", false)]
    [InlineData("0.9.1", "0.9.2", false)]
    [InlineData("nonsense", "0.9.2", false)]
    public void Compares_versions_by_number(string latest, string current, bool newer) =>
        Assert.Equal(newer, GitHubReleaseCheck.IsNewer(latest, current));

    [Fact]
    public async Task The_version_endpoint_reports_a_newer_release()
    {
        using var data = new TempDataDirectory();
        await using var factory = new ApiFactory(data.Path, b => b.ConfigureTestServices(s =>
            s.AddSingleton<IReleaseCheck>(new FixedReleaseCheck(new LatestRelease("99.0.0", "https://github.com/Sandmaann/JobTrail/releases/tag/v99.0.0", null)))));
        using var client = factory.CreateClient();
        (await client.PostAsJsonAsync("/api/setup/", new { email = "alex@example.org", password = "correct horse battery" }, Ct))
            .EnsureSuccessStatusCode();

        var version = await client.GetFromJsonAsync<AppVersion>("/api/version", Ct);

        Assert.True(version!.UpdateAvailable);
        Assert.Equal("99.0.0", version.Latest?.Version);
        Assert.Equal(VersionEndpoints.Current, version.Version);
    }

    private static GitHubReleaseCheck Check(FakeHandler handler, TimeProvider time, bool enabled = true) =>
        new(new FakeHttpClientFactory(handler), Options.Create(new UpdateOptions { Check = enabled }), time,
            NullLogger<GitHubReleaseCheck>.Instance);

    private static HttpResponseMessage Json(string json) =>
        new(HttpStatusCode.OK) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") };

    private sealed class FixedReleaseCheck(LatestRelease release) : IReleaseCheck
    {
        public Task<LatestRelease?> GetLatestAsync(CancellationToken cancellationToken) => Task.FromResult<LatestRelease?>(release);
    }

    private sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public int Requests { get; private set; }

        public Uri? LastUri { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            LastUri = request.RequestUri;
            return Task.FromResult(respond(request));
        }
    }

    private sealed class FakeHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }
}
