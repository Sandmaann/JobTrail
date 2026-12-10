using JobTrail.Application.Capture;

namespace JobTrail.Application.Tests.Capture;

public class PostingPageParserTests
{
    [Fact]
    public void Reads_json_ld_job_posting()
    {
        var page = PostingPageParser.Parse(Sample("jsonld-posting.html"));

        Assert.Equal("Software Developer (m/w/d) – Example Software GmbH Karriere", page.Title);
        var posting = Assert.IsType<StructuredPosting>(page.Structured);
        Assert.Equal("Software Developer (m/w/d)", posting.Title);
        Assert.Equal("Example Software GmbH", posting.Company);
        Assert.Equal("Example City, Bayern, DE; Sample Town, DE", posting.Location);
        Assert.Equal("Remote", posting.Remote);
        Assert.Equal("60000–70000 EUR / year", posting.Salary);
        Assert.Equal("Wir suchen Verstärkung für unser Team.\n\nDeine Aufgaben\n\n- Backend mit .NET\n- Code Reviews", posting.Description);
        Assert.StartsWith("Title: Software Developer (m/w/d)\nCompany: Example Software GmbH\nLocation:", page.Text, StringComparison.Ordinal);
        Assert.EndsWith("- Code Reviews", page.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Without_json_ld_reads_the_main_text()
    {
        var page = PostingPageParser.Parse(Sample("plain-posting.html"));

        Assert.Null(page.Structured);
        Assert.Equal("Projektmanager:in IT | Sample Logistics AG", page.Title);
        Assert.StartsWith("Projektmanager:in IT\n\nStandort: Example City · Hybrid (2 Tage Büro)", page.Text, StringComparison.Ordinal);
        Assert.Contains("- Du leitest IT-Projekte von der Idee bis zum Rollout.", page.Text, StringComparison.Ordinal);
        Assert.Contains("Gehalt: 65.000 € bis 75.000 € im Jahr.", page.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("Impressum", page.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("Karriere", page.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("dataLayer", page.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("<", page.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Empty_shell_has_almost_no_text()
    {
        var page = PostingPageParser.Parse(Sample("empty-shell.html"));

        Assert.Null(page.Structured);
        Assert.Equal(string.Empty, page.Text);
    }

    [Theory]
    [InlineData("""[{"@type":"Organization"},{"@type":["Thing","JobPosting"],"title":"Developer"}]""")]
    [InlineData("""{"@type":"JobPosting","title":"Developer","hiringOrganization":"Example GmbH","baseSalary":{"currency":"EUR","value":{"value":"55000"}}}""")]
    public void Finds_job_postings_in_lists_and_with_simple_values(string json)
    {
        var page = PostingPageParser.Parse($"""<html><script type="application/ld+json">{json}</script></html>""");

        Assert.Equal("Developer", page.Structured?.Title);
    }

    [Fact]
    public void Invalid_json_ld_is_ignored()
    {
        var page = PostingPageParser.Parse("""<html><script type="application/ld+json">{ not json</script><main><p>Text</p></main></html>""");

        Assert.Null(page.Structured);
        Assert.Equal("Text", page.Text);
    }

    private static string Sample(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Capture", "Samples", name));
}
