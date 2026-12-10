namespace JobTrail.Application.Capture;

/// <summary>A downloaded HTML page; <c>Url</c> is the final URL after redirects.</summary>
public sealed record FetchedPage(Uri Url, string Html);

/// <summary>
/// Loads one web page on the user's request: a single request, no crawling, no retries. Implemented in Infrastructure
/// with a timeout, a size limit and protection against requests into the local network.
/// </summary>
public interface IWebPageFetcher
{
    /// <exception cref="Common.UnprocessableException">With a code from <see cref="LinkErrorCodes"/>.</exception>
    Task<FetchedPage> FetchAsync(Uri url, CancellationToken cancellationToken);
}

/// <summary>Stable error codes for loading a link; the UI asks for pasted text instead.</summary>
public static class LinkErrorCodes
{
    /// <summary>Not an http(s) URL, or it points into the local network.</summary>
    public const string NotAllowed = "link_not_allowed";

    /// <summary>The page could not be loaded (blocked, error status, timeout, too large, not HTML).</summary>
    public const string FetchFailed = "link_fetch_failed";

    /// <summary>The page loaded but has no usable text (e.g. it needs JavaScript or a login).</summary>
    public const string NoContent = "link_no_content";
}
