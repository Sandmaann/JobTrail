using JobTrail.Application.Capture;

namespace JobTrail.Application.Tests.Capture;

public sealed class PostingUrlTests
{
    [Theory]
    [InlineData("https://jobs.example.com/1", "https://jobs.example.com/1")]
    [InlineData("https://Jobs.Example.com/1/", "https://jobs.example.com/1")]
    [InlineData("https://jobs.example.com/1#apply", "https://jobs.example.com/1")]
    [InlineData("https://jobs.example.com/1?utm_source=mail&id=7&fbclid=abc", "https://jobs.example.com/1?id=7")]
    [InlineData("https://jobs.example.com/?gclid=1", "https://jobs.example.com")]
    [InlineData("http://jobs.example.com:8080/a/b/", "http://jobs.example.com:8080/a/b")]
    [InlineData(" https://jobs.example.com/1 ", "https://jobs.example.com/1")]
    public void Normalize_drops_fragment_tracking_and_trailing_slash(string url, string expected) =>
        Assert.Equal(expected, PostingUrl.Normalize(url));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("jobs.example.com/1")]
    [InlineData("ftp://example.com/x")]
    [InlineData("javascript:alert(1)")]
    public void Normalize_rejects_non_web_links(string? url) => Assert.Null(PostingUrl.Normalize(url));

    [Fact]
    public void Different_postings_stay_different()
    {
        Assert.False(PostingUrl.SameAs("https://jobs.example.com/1?id=7", "https://jobs.example.com/1?id=8"));
        Assert.False(PostingUrl.SameAs("https://jobs.example.com/1", "https://jobs.example.com/12"));
        Assert.True(PostingUrl.SameAs("https://jobs.example.com/1?utm_medium=x", "https://jobs.example.com/1/#top"));
    }

    [Fact]
    public void Search_prefix_is_scheme_host_and_path() =>
        Assert.Equal("https://jobs.example.com/1", PostingUrl.SearchPrefix("https://jobs.example.com/1/?id=7"));
}
