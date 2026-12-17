using System.Net;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;
using IPNetwork = System.Net.IPNetwork;

namespace JobTrail.Api.Security;

/// <summary>A reverse proxy in front of the app that terminates HTTPS.</summary>
public sealed class ReverseProxyOptions
{
    public const string SectionName = "ReverseProxy";

    /// <summary>
    /// Addresses or networks (<c>192.168.1.5</c>, <c>172.18.0.0/16</c>) of the proxy, separated by commas or spaces. Only
    /// requests from there may set the forwarded headers. Empty: no proxy, the headers are ignored.
    /// </summary>
    public string? Trusted { get; set; }

    public bool IsConfigured => Entries.Length > 0;

    private string[] Entries => (Trusted ?? string.Empty).Split([',', ' '], StringSplitOptions.RemoveEmptyEntries);

    /// <summary>The trusted networks; a single address is a network of one.</summary>
    /// <returns>False when an entry is neither an address nor a network.</returns>
    public bool TryGetNetworks(out IReadOnlyList<IPNetwork> networks)
    {
        var result = new List<IPNetwork>();
        networks = result;
        foreach (var entry in Entries)
        {
            if (IPAddress.TryParse(entry, out var address))
            {
                result.Add(new IPNetwork(address, address.GetAddressBytes().Length * 8));
            }
            else if (IPNetwork.TryParse(entry, out var network))
            {
                result.Add(network);
            }
            else
            {
                return false;
            }
        }

        return true;
    }
}

public static class ReverseProxyExtensions
{
    public static IServiceCollection AddReverseProxy(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<ReverseProxyOptions>()
            .Bind(configuration.GetSection(ReverseProxyOptions.SectionName))
            .Validate(o => o.TryGetNetworks(out _), "ReverseProxy:Trusted must list IP addresses or networks such as 172.18.0.0/16.")
            .ValidateOnStart();
        services.AddOptions<ForwardedHeadersOptions>().Configure<IOptions<ReverseProxyOptions>>((headers, proxy) =>
        {
            headers.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

            // every hop is checked against the trusted networks, so the number of hops needs no limit
            headers.ForwardLimit = null;
            headers.KnownProxies.Clear();
            headers.KnownIPNetworks.Clear();
            proxy.Value.TryGetNetworks(out var networks);
            foreach (var network in networks)
            {
                headers.KnownIPNetworks.Add(network);
            }
        });
        return services;
    }

    /// <summary>
    /// With a trusted proxy: takes scheme and client address from its headers and sends HSTS over HTTPS. Must run first,
    /// so everything after it sees the real scheme and client. Without one it does nothing.
    /// </summary>
    public static WebApplication UseReverseProxy(this WebApplication app)
    {
        // with an empty list of known networks, the middleware would trust everyone
        if (!app.Services.GetRequiredService<IOptions<ReverseProxyOptions>>().Value.IsConfigured)
        {
            return app;
        }

        app.UseForwardedHeaders();
        app.Use((context, next) =>
        {
            if (context.Request.IsHttps)
            {
                context.Response.OnStarting(() =>
                {
                    // 180 days, only for this host: other services may share the domain
                    context.Response.Headers.StrictTransportSecurity = "max-age=15552000";
                    return Task.CompletedTask;
                });
            }

            return next(context);
        });
        return app;
    }
}
