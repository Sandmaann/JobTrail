using JobTrail.Application.Common;

namespace JobTrail.Application.Capture;

/// <summary>
/// A posting page loaded from a link, ready for extraction. <c>Url</c> is the final URL after redirects,
/// <c>Structured</c> the schema.org JSON-LD posting data if the page has it.
/// </summary>
public sealed record LoadedPostingPage(string Url, string? PageTitle, string Text, StructuredPosting? Structured)
{
    /// <summary>The page as input for <see cref="IPostingExtractor"/>.</summary>
    public PostingSource ToSource() => new(Text, Url, PageTitle);
}

/// <summary>Loads a posting page from a link the user entered (one request per click).</summary>
public interface IPostingPageLoader
{
    /// <exception cref="UnprocessableException">With a code from <see cref="LinkErrorCodes"/>; the UI then asks for pasted text.</exception>
    Task<LoadedPostingPage> LoadAsync(string url, CancellationToken cancellationToken);
}

internal sealed class PostingPageLoader(IWebPageFetcher fetcher) : IPostingPageLoader
{
    /// <summary>Pages with less text are usually empty shells that need JavaScript or a login.</summary>
    internal const int MinTextLength = 200;

    public async Task<LoadedPostingPage> LoadAsync(string url, CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            throw new UnprocessableException(LinkErrorCodes.NotAllowed, "Only http and https links can be loaded.");
        }

        var page = await fetcher.FetchAsync(uri, cancellationToken);
        var parsed = PostingPageParser.Parse(page.Html);
        if (parsed.Structured is null && parsed.Text.Length < MinTextLength)
        {
            throw new UnprocessableException(LinkErrorCodes.NoContent, "The page has no readable posting text.");
        }

        return new LoadedPostingPage(page.Url.ToString(), parsed.Title, parsed.Text, parsed.Structured);
    }
}
