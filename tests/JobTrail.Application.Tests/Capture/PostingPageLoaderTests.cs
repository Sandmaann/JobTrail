using JobTrail.Application.Capture;
using JobTrail.Application.Common;

namespace JobTrail.Application.Tests.Capture;

public class PostingPageLoaderTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Loads_and_parses_the_page()
    {
        var fetcher = new FakeFetcher(Sample("plain-posting.html"), new Uri("https://careers.example.com/jobs/42"));

        var page = await new PostingPageLoader(fetcher).LoadAsync(" https://example.com/j/42 ", Ct);

        Assert.Equal(new Uri("https://example.com/j/42"), fetcher.Requested);
        Assert.Equal("https://careers.example.com/jobs/42", page.Url);
        Assert.Equal("Projektmanager:in IT | Sample Logistics AG", page.PageTitle);
        Assert.Equal(new PostingSource(page.Text, page.Url, page.PageTitle), page.ToSource());
    }

    [Fact]
    public async Task Json_ld_page_counts_as_content_even_if_short()
    {
        var html = """<script type="application/ld+json">{"@type":"JobPosting","title":"Developer"}</script>""";

        var page = await new PostingPageLoader(new FakeFetcher(html)).LoadAsync("https://example.com", Ct);

        Assert.Equal("Developer", page.Structured?.Title);
    }

    [Fact]
    public async Task Page_without_usable_text_is_no_content()
    {
        var error = await Assert.ThrowsAsync<UnprocessableException>(
            () => new PostingPageLoader(new FakeFetcher(Sample("empty-shell.html"))).LoadAsync("https://example.com", Ct));

        Assert.Equal(LinkErrorCodes.NoContent, error.Code);
    }

    [Theory]
    [InlineData("ftp://example.com/job")]
    [InlineData("file:///etc/passwd")]
    [InlineData("example.com/job")]
    [InlineData("")]
    public async Task Only_http_links_are_loaded(string url)
    {
        var fetcher = new FakeFetcher("<html></html>");

        var error = await Assert.ThrowsAsync<UnprocessableException>(() => new PostingPageLoader(fetcher).LoadAsync(url, Ct));

        Assert.Equal(LinkErrorCodes.NotAllowed, error.Code);
        Assert.Null(fetcher.Requested);
    }

    private static string Sample(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Capture", "Samples", name));

    private sealed class FakeFetcher(string html, Uri? finalUrl = null) : IWebPageFetcher
    {
        public Uri? Requested { get; private set; }

        public Task<FetchedPage> FetchAsync(Uri url, CancellationToken cancellationToken)
        {
            Requested = url;
            return Task.FromResult(new FetchedPage(finalUrl ?? url, html));
        }
    }
}
