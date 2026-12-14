using JobTrail.Domain.Common;
using JobTrail.Domain.Companies;
using JobTrail.Domain.Postings;

namespace JobTrail.Domain.Tests.Companies;

public class CompanyTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("Example Software GmbH", "example software")]
    [InlineData("  Example   Software  ", "example software")]
    [InlineData("Sample Robotics AG", "sample robotics")]
    [InlineData("Demo Labs GmbH & Co. KG", "demo labs")]
    [InlineData("Muster Consulting SE", "muster consulting")]
    [InlineData("Acme Inc.", "acme")]
    [InlineData("Fantasia Holding (Parent Group)", "fantasia holding (parent group)")]
    [InlineData("AG Analytics", "ag analytics")]
    public void Normalized_name_ignores_case_whitespace_and_legal_form(string name, string expected)
    {
        Assert.Equal(expected, CompanyName.Normalize(name));
    }

    [Fact]
    public void Name_is_required()
    {
        var error = Assert.Throws<DomainException>(() => new Company("   ", CompanyKind.Employer));

        Assert.Equal(DomainErrorCodes.Required, error.Code);
    }

    [Fact]
    public void Renaming_updates_the_normalized_name()
    {
        var company = new Company("Example Software GmbH", CompanyKind.Employer);

        company.Rename("Example Systems GmbH");

        Assert.Equal("Example Systems GmbH", company.Name);
        Assert.Equal("example systems", company.NormalizedName);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public void Rating_must_be_between_one_and_five(int rating)
    {
        var company = new Company("Example Software GmbH", CompanyKind.Employer);

        Assert.Throws<DomainException>(() => company.UpdateDetails(company.Details with { Rating = rating }));
    }

    [Fact]
    public void Contact_needs_a_name()
    {
        Assert.Throws<DomainException>(() => new Contact(Guid.NewGuid(), new ContactDetails("")));
    }

    [Fact]
    public void Company_contact_and_posting_can_be_archived_and_restored()
    {
        var company = new Company("Example Software GmbH", CompanyKind.Employer);
        var contact = new Contact(company.Id, new ContactDetails("Erika Example"));
        var posting = new JobPosting(company.Id, new JobPostingDetails("Software Developer"), Now);

        IArchivable[] items = [company, contact, posting];
        foreach (var item in items)
        {
            item.Archive(Now);
            Assert.True(item.IsArchived);
            item.Restore();
            Assert.False(item.IsArchived);
        }
    }

    [Fact]
    public void Posting_title_is_required()
    {
        Assert.Throws<DomainException>(() => new JobPosting(Guid.NewGuid(), new JobPostingDetails(" "), Now));
    }

    [Theory]
    [InlineData("https://jobs.example.com/123")]
    [InlineData("http://example.org/job")]
    public void Sighting_accepts_web_urls(string url)
    {
        var posting = new JobPosting(Guid.NewGuid(), new JobPostingDetails("Software Developer"), Now);

        var sighting = posting.AddSighting("Manual", url, Now);

        Assert.Equal(url, sighting.Url);
        Assert.Single(posting.Sightings);
    }

    [Theory]
    [InlineData("not a url")]
    [InlineData("ftp://example.com/file")]
    [InlineData("javascript:alert(1)")]
    public void Sighting_rejects_other_urls(string url)
    {
        var posting = new JobPosting(Guid.NewGuid(), new JobPostingDetails("Software Developer"), Now);

        var error = Assert.Throws<DomainException>(() => posting.AddSighting("Manual", url, Now));

        Assert.Equal(DomainErrorCodes.InvalidUrl, error.Code);
    }

    [Fact]
    public void Aliases_skip_the_own_name_and_duplicates()
    {
        var company = new Company("Muster GmbH", CompanyKind.Employer);

        company.AddAliases(["muster", "muster group", "muster group", ""]);

        Assert.Equal(["muster group"], company.Aliases);
    }

    [Fact]
    public void Renaming_to_an_alias_removes_it_from_the_aliases()
    {
        var company = new Company("Muster GmbH", CompanyKind.Employer);
        company.AddAliases(["muster group"]);

        company.Rename("Muster Group");

        Assert.Empty(company.Aliases);
    }
}
