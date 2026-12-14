using System.Net;
using JobTrail.Api.Security;
using JobTrail.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;

namespace JobTrail.Api.Tests;

public sealed class SpaHostingTests : IDisposable
{
    private const string IndexHtml = "<!doctype html><title>Shukatsu</title>";
    private readonly TempDataDirectory _data = new();
    private readonly TempDataDirectory _webRoot = new();
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public SpaHostingTests()
    {
        File.WriteAllText(Path.Combine(_webRoot.Path, "index.html"), IndexHtml);
        File.WriteAllText(Path.Combine(_webRoot.Path, "main-ABCD1234.js"), "console.log('app');");
        File.WriteAllText(Path.Combine(_webRoot.Path, "favicon.ico"), "icon");

        _factory = new ApiFactory(_data.Path, b => b.UseSetting(WebHostDefaults.WebRootKey, _webRoot.Path));
        _client = _factory.CreateClient();
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/applications")]
    [InlineData("/companies/42/contacts")]
    public async Task Client_routes_return_index_html_without_caching(string path)
    {
        var response = await GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(IndexHtml, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.True(response.Headers.CacheControl?.NoCache);
    }

    [Fact]
    public async Task Hashed_assets_are_cached_long_term()
    {
        var response = await GetAsync("/main-ABCD1234.js");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(TimeSpan.FromDays(365), response.Headers.CacheControl?.MaxAge);
        Assert.Contains(response.Headers.CacheControl!.Extensions, e => e.Name == "immutable");
    }

    [Fact]
    public async Task Unhashed_files_get_no_long_term_caching()
    {
        var response = await GetAsync("/favicon.ico");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(response.Headers.CacheControl?.MaxAge);
    }

    [Theory]
    [InlineData("/api/does-not-exist")]
    [InlineData("/api")]
    [InlineData("/health/unknown")]
    [InlineData("/missing-ABCD1234.js")]
    public async Task Unknown_api_health_and_file_paths_return_404_instead_of_the_app(string path)
    {
        var response = await GetAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/main-ABCD1234.js")]
    [InlineData("/api/auth/me")]
    [InlineData("/api/does-not-exist")]
    [InlineData("/health/live")]
    public async Task Every_response_has_the_security_headers(string path)
    {
        var response = await GetAsync(path);

        Assert.Equal(SecurityHeaders.ContentSecurityPolicy, string.Join(";", response.Headers.GetValues("Content-Security-Policy")));
        Assert.Contains("frame-ancestors 'none'", SecurityHeaders.ContentSecurityPolicy, StringComparison.Ordinal);
        Assert.Contains("script-src 'self';", SecurityHeaders.ContentSecurityPolicy, StringComparison.Ordinal);
        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal("DENY", Assert.Single(response.Headers.GetValues("X-Frame-Options")));
        Assert.Equal("no-referrer", Assert.Single(response.Headers.GetValues("Referrer-Policy")));
    }

    private Task<HttpResponseMessage> GetAsync(string path) =>
        _client.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _webRoot.Dispose();
        _data.Dispose();
    }
}
