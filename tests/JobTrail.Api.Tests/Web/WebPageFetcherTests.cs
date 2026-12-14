using System.Net;
using System.Text;
using JobTrail.Application.Capture;
using JobTrail.Application.Common;
using JobTrail.Infrastructure.Web;

namespace JobTrail.Api.Tests.Web;

/// <summary>The page fetcher against a fake HTTP handler, and the address filter; no requests leave the machine.</summary>
public sealed class WebPageFetcherTests
{
    private static readonly Uri Url = new("https://careers.example.com/jobs/42");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Returns_the_html_and_the_final_url()
    {
        var handler = new FakeHandler(request => Html("<html>Stelle</html>", request, finalUrl: new Uri("https://careers.example.com/jobs/42-developer")));

        var page = await new WebPageFetcher(new HttpClient(handler)).FetchAsync(Url, Ct);

        Assert.Equal(new Uri("https://careers.example.com/jobs/42-developer"), page.Url);
        Assert.Equal("<html>Stelle</html>", page.Html);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task Decodes_the_charset_of_the_response()
    {
        var bytes = Encoding.Latin1.GetBytes("<p>Büro</p>");
        var handler = new FakeHandler(request => new HttpResponseMessage(HttpStatusCode.OK)
        {
            RequestMessage = request,
            Content = new ByteArrayContent(bytes) { Headers = { { "Content-Type", "text/html; charset=windows-1252" } } },
        });

        var page = await new WebPageFetcher(new HttpClient(handler)).FetchAsync(Url, Ct);

        Assert.Equal("<p>Büro</p>", page.Html);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task Error_status_fails_once_without_retry(HttpStatusCode status)
    {
        var handler = new FakeHandler(request => new HttpResponseMessage(status) { RequestMessage = request });

        var error = await Assert.ThrowsAsync<UnprocessableException>(() => new WebPageFetcher(new HttpClient(handler)).FetchAsync(Url, Ct));

        Assert.Equal(LinkErrorCodes.FetchFailed, error.Code);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task Non_html_content_fails()
    {
        var handler = new FakeHandler(request => new HttpResponseMessage(HttpStatusCode.OK)
        {
            RequestMessage = request,
            Content = new ByteArrayContent([1, 2, 3]) { Headers = { { "Content-Type", "application/pdf" } } },
        });

        var error = await Assert.ThrowsAsync<UnprocessableException>(() => new WebPageFetcher(new HttpClient(handler)).FetchAsync(Url, Ct));

        Assert.Equal(LinkErrorCodes.FetchFailed, error.Code);
    }

    [Fact]
    public async Task Too_large_page_fails()
    {
        var handler = new FakeHandler(request => Html(new string('x', WebPageFetcher.MaxBytes + 1), request));

        var error = await Assert.ThrowsAsync<UnprocessableException>(() => new WebPageFetcher(new HttpClient(handler)).FetchAsync(Url, Ct));

        Assert.Equal(LinkErrorCodes.FetchFailed, error.Code);
    }

    [Fact]
    public async Task Redirect_to_a_non_http_target_is_not_allowed()
    {
        var handler = new FakeHandler(request => Html("<html></html>", request, finalUrl: new Uri("ftp://files.example.com/job")));

        var error = await Assert.ThrowsAsync<UnprocessableException>(() => new WebPageFetcher(new HttpClient(handler)).FetchAsync(Url, Ct));

        Assert.Equal(LinkErrorCodes.NotAllowed, error.Code);
    }

    [Fact]
    public async Task Unreachable_host_and_timeout_fail()
    {
        var unreachable = new FakeHandler(_ => throw new HttpRequestException("No such host"));
        var slow = new FakeHandler(_ => throw new TaskCanceledException("Timeout", new TimeoutException()));

        Assert.Equal(LinkErrorCodes.FetchFailed, (await Assert.ThrowsAsync<UnprocessableException>(
            () => new WebPageFetcher(new HttpClient(unreachable)).FetchAsync(Url, Ct))).Code);
        Assert.Equal(LinkErrorCodes.FetchFailed, (await Assert.ThrowsAsync<UnprocessableException>(
            () => new WebPageFetcher(new HttpClient(slow)).FetchAsync(Url, Ct))).Code);
    }

    [Theory]
    [InlineData("http://localhost:9/")]
    [InlineData("http://127.0.0.1:9/")]
    [InlineData("http://[::1]:9/")]
    public async Task Local_addresses_are_refused_before_connecting(string url)
    {
        using var client = new HttpClient(new SocketsHttpHandler { ConnectCallback = PublicAddressFilter.ConnectAsync, UseProxy = false });

        var error = await Assert.ThrowsAsync<UnprocessableException>(() => new WebPageFetcher(client).FetchAsync(new Uri(url), Ct));

        Assert.Equal(LinkErrorCodes.NotAllowed, error.Code);
    }

    [Theory]
    [InlineData("10.1.2.3", false)]
    [InlineData("172.16.0.1", false)]
    [InlineData("172.31.255.255", false)]
    [InlineData("192.168.178.1", false)]
    [InlineData("127.0.0.1", false)]
    [InlineData("169.254.169.254", false)]
    [InlineData("100.64.0.1", false)]
    [InlineData("0.0.0.0", false)]
    [InlineData("224.0.0.1", false)]
    [InlineData("::1", false)]
    [InlineData("fe80::1", false)]
    [InlineData("fd00::1", false)]
    [InlineData("::ffff:192.168.1.1", false)]
    [InlineData("64:ff9b::c0a8:101", false)] // NAT64 with 192.168.1.1
    [InlineData("64:ff9b::a00:1", false)] // NAT64 with 10.0.0.1
    [InlineData("64:ff9b::5db8:d822", true)] // NAT64 with 93.184.216.34
    [InlineData("64:ff9b:1::5db8:d822", false)] // local-use NAT64 prefix
    [InlineData("2002:c0a8:101::1", false)] // 6to4 with 192.168.1.1
    [InlineData("2002:7f00:1::1", false)] // 6to4 with 127.0.0.1
    [InlineData("2002:5db8:d822::1", true)] // 6to4 with 93.184.216.34
    [InlineData("::c0a8:101", false)] // IPv4-compatible with 192.168.1.1
    [InlineData("2001:db8::1", false)] // documentation
    [InlineData("93.184.216.34", true)]
    [InlineData("172.32.0.1", true)]
    [InlineData("2606:2800:220:1:248:1893:25c8:1946", true)]
    public void Only_public_addresses_are_allowed(string address, bool expected) =>
        Assert.Equal(expected, PublicAddressFilter.IsPublic(IPAddress.Parse(address)));

    [Fact]
    public async Task Ftp_link_is_refused()
    {
        var handler = new FakeHandler(request => Html("<html></html>", request));

        var error = await Assert.ThrowsAsync<UnprocessableException>(
            () => new WebPageFetcher(new HttpClient(handler)).FetchAsync(new Uri("ftp://example.com/job"), Ct));

        Assert.Equal(LinkErrorCodes.NotAllowed, error.Code);
        Assert.Equal(0, handler.Calls);
    }

    private static HttpResponseMessage Html(string html, HttpRequestMessage request, Uri? finalUrl = null)
    {
        if (finalUrl is not null)
        {
            request.RequestUri = finalUrl;
        }

        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            RequestMessage = request,
            Content = new StringContent(html, Encoding.UTF8, "text/html"),
        };
    }

    private sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(respond(request));
        }
    }
}
