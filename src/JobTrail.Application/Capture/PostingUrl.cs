namespace JobTrail.Application.Capture;

/// <summary>
/// Compares posting links: the fragment, tracking parameters (<c>utm_*</c>, click ids), the case of the host and a
/// trailing slash do not make a link different.
/// </summary>
public static class PostingUrl
{
    private static readonly string[] TrackingPrefixes = ["utm_"];
    private static readonly HashSet<string> TrackingParameters = new(StringComparer.OrdinalIgnoreCase)
    {
        "fbclid", "gclid", "msclkid", "mc_cid", "mc_eid", "trk", "trackingId", "refId",
        // parameters job alert mails add to their links
        "alid", "emc", "lipi", "midSig", "midToken", "tk", "trkEmail",
    };

    /// <summary>The normalized link, or null when the value is not an absolute http(s) link.</summary>
    public static string? Normalize(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)
            || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return null;
        }

        var query = uri.Query.TrimStart('?')
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Where(p => !IsTracking(p.Split('=', 2)[0]))
            .ToList();
        var path = uri.AbsolutePath.Length > 1 ? uri.AbsolutePath.TrimEnd('/') : string.Empty;
        var port = uri.IsDefaultPort ? string.Empty : $":{uri.Port}";
        return $"{uri.Scheme}://{uri.Host.ToLowerInvariant()}{port}{path}{(query.Count > 0 ? "?" + string.Join('&', query) : string.Empty)}";
    }

    /// <summary>The part every stored variant of the link starts with (scheme, host, path), for a prefix search.</summary>
    public static string? SearchPrefix(string? url)
    {
        var normalized = Normalize(url);
        return normalized is null ? null : normalized.Split('?', 2)[0];
    }

    public static bool SameAs(string? a, string? b) => Normalize(a) is { } left && left == Normalize(b);

    private static bool IsTracking(string name) =>
        TrackingParameters.Contains(name) || TrackingPrefixes.Any(p => name.StartsWith(p, StringComparison.OrdinalIgnoreCase));
}
