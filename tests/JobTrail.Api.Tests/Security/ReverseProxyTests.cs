using System.Net;
using System.Text;
using JobTrail.Api.Security;
using JobTrail.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Options;

namespace JobTrail.Api.Tests.Security;

public sealed class ReverseProxyTests : IDisposable
{
    private const string Proxy = "172.18.0.5";
    private readonly TempDataDirectory _data = new();

    public void Dispose() => _data.Dispose();

    [Theory]
    [InlineData("172.18.0.0/16", Proxy)]
    [InlineData("10.0.0.1, 172.18.0.5", Proxy)]
    [InlineData("172.18.0.0/16", "::ffff:172.18.0.5")] // how a dual-stack socket reports IPv4 clients
    [InlineData("fd00::/8", "fd00::5")]
    public async Task Trusted_proxy_makes_the_cookie_secure_and_sends_hsts(string trusted, string address)
    {
        await using var factory = Factory(trusted);

        var response = await SetUpAsync(factory, address, forwardedProto: "https");

        Assert.Contains("; secure", response.Headers.SetCookie.ToString(), StringComparison.Ordinal);
        Assert.Equal("max-age=15552000", response.Headers.StrictTransportSecurity);
    }

    [Theory]
    [InlineData(null, Proxy, "https")]
    [InlineData(" ", Proxy, "https")]
    [InlineData("172.18.0.0/16", "192.168.1.20", "https")] // not the proxy
    [InlineData("172.18.0.0/16", Proxy, "http")]
    [InlineData("172.18.0.0/16", Proxy, null)]
    public async Task Otherwise_nothing_changes(string? trusted, string address, string? forwardedProto)
    {
        await using var factory = Factory(trusted);

        var response = await SetUpAsync(factory, address, forwardedProto);

        Assert.DoesNotContain("secure", response.Headers.SetCookie.ToString(), StringComparison.Ordinal);
        Assert.Empty(response.Headers.StrictTransportSecurity.ToString());
    }

    [Fact]
    public async Task Failed_tokens_are_counted_per_client_behind_the_proxy()
    {
        await using var factory = Factory("172.18.0.0/16");
        await FailTokensAsync(factory, _ => "203.0.113.1");

        Assert.Equal(StatusCodes.Status429TooManyRequests, await TryTokenAsync(factory, Proxy, "203.0.113.1"));
        Assert.Equal(StatusCodes.Status401Unauthorized, await TryTokenAsync(factory, Proxy, "203.0.113.2"));

        // an address the client made up stands before the one the proxy added
        Assert.Equal(StatusCodes.Status429TooManyRequests, await TryTokenAsync(factory, Proxy, "198.51.100.9, 203.0.113.1"));
    }

    [Fact]
    public async Task Spoofed_client_address_from_elsewhere_is_ignored()
    {
        await using var factory = Factory("172.18.0.0/16");
        await FailTokensAsync(factory, i => $"203.0.113.{i}", remote: "192.168.1.20");

        Assert.Equal(StatusCodes.Status429TooManyRequests, await TryTokenAsync(factory, "192.168.1.20", "203.0.113.200"));
    }

    [Theory]
    [InlineData("proxy.example.org")]
    [InlineData("172.18.0.0/33")]
    [InlineData("10.0.0.1, nonsense")]
    public void Invalid_setting_stops_the_start(string trusted)
    {
        using var factory = Factory(trusted);

        var error = Assert.Throws<OptionsValidationException>(() => factory.Server);

        Assert.Contains("ReverseProxy:Trusted", error.Message, StringComparison.Ordinal);
    }

    private ApiFactory Factory(string? trusted) =>
        new(_data.Path, builder => builder.UseSetting($"{ReverseProxyOptions.SectionName}:{nameof(ReverseProxyOptions.Trusted)}", trusted));

    private static async Task<HttpResponse> SetUpAsync(ApiFactory factory, string remote, string? forwardedProto)
    {
        var body = Encoding.UTF8.GetBytes("""{ "email": "alex@example.org", "password": "correct horse battery" }""");
        var context = await factory.Server.SendAsync(
            c =>
            {
                c.Connection.RemoteIpAddress = IPAddress.Parse(remote);
                c.Request.Method = HttpMethods.Post;
                c.Request.Path = "/api/setup/";
                c.Request.ContentType = "application/json";
                c.Request.ContentLength = body.Length;
                c.Request.Body = new MemoryStream(body);
                c.Features.Set<IHttpRequestBodyDetectionFeature>(new WithBody());
                c.Request.Headers["X-Forwarded-For"] = "203.0.113.1";
                if (forwardedProto is not null)
                {
                    c.Request.Headers["X-Forwarded-Proto"] = forwardedProto;
                }
            },
            TestContext.Current.CancellationToken);
        Assert.True(context.Response.StatusCode < 300, $"Status {context.Response.StatusCode}");
        return context.Response;
    }

    private static async Task FailTokensAsync(ApiFactory factory, Func<int, string> forwardedFor, string remote = Proxy)
    {
        for (var i = 1; i <= 10; i++)
        {
            Assert.Equal(StatusCodes.Status401Unauthorized, await TryTokenAsync(factory, remote, forwardedFor(i)));
        }
    }

    private static async Task<int> TryTokenAsync(ApiFactory factory, string remote, string forwardedFor)
    {
        var context = await factory.Server.SendAsync(
            c =>
            {
                c.Connection.RemoteIpAddress = IPAddress.Parse(remote);
                c.Request.Path = "/api/applications";
                c.Request.Headers.Authorization = "Bearer jt_wrong";
                c.Request.Headers["X-Forwarded-For"] = forwardedFor;
            },
            TestContext.Current.CancellationToken);
        return context.Response.StatusCode;
    }

    /// <summary>The test server does not announce a body by itself when the request is built by hand.</summary>
    private sealed class WithBody : IHttpRequestBodyDetectionFeature
    {
        public bool CanHaveBody => true;
    }
}
