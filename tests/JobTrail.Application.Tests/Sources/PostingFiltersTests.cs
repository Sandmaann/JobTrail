using JobTrail.Application.Sources;
using JobTrail.Domain.Postings;
using JobTrail.Domain.Search;

namespace JobTrail.Application.Tests.Sources;

public class PostingFiltersTests
{
    private static SearchProfile Profile(IReadOnlyList<string>? required = null, IReadOnlyList<string>? excluded = null, int? radius = null) =>
        new(new SearchProfileDetails(["Developer"], "Example City", radius, required ?? [], excluded ?? [], null));

    private static SourcePosting Posting(string title = "Backend Developer", string? description = null, double? distance = null) =>
        new("1", title, "Muster GmbH", Description: description, DistanceKm: distance);

    [Theory]
    [InlineData("Praktikum Backend Developer", null, "Praktikum")]
    [InlineData("Backend Developer", "Eine Praktikumsstelle im Team.", "Praktikum")]
    [InlineData("Werkstudent (m/w/d) Backend", null, "Werkstudent")]
    public void Excluded_words_dismiss_the_posting(string title, string? description, string word)
    {
        var filter = PostingFilters.Check(Posting(title, description), Profile(excluded: ["Werkstudent", "Praktikum"]));

        Assert.Equal(new PostingFilter(FilterReason.ExcludedWord, word), filter);
    }

    [Fact]
    public void Words_inside_other_words_do_not_count()
    {
        Assert.Null(PostingFilters.Check(Posting("Backend Developer", "Kein Pflichtpraktikum nötig."), Profile(excluded: ["Praktikum"])));
    }

    [Theory]
    [InlineData("C# Developer", null)]
    [InlineData("Backend Developer", "Wir arbeiten mit c# und .NET")]
    public void One_required_word_is_enough(string title, string? description)
    {
        Assert.Null(PostingFilters.Check(Posting(title, description), Profile(required: ["C#", "Java"])));
    }

    [Fact]
    public void Missing_required_words_dismiss_the_posting()
    {
        var filter = PostingFilters.Check(Posting("Frontend Developer", "React und TypeScript"), Profile(required: ["C#", ".NET"]));

        Assert.Equal(new PostingFilter(FilterReason.MissingRequiredWord), filter);
    }

    [Fact]
    public void Words_starting_with_a_sign_match_anywhere()
    {
        Assert.True(PostingFilters.Contains("ASP.NET Core", ".NET"));
    }

    [Theory]
    [InlineData("Fragen an info@firma.net")]
    [InlineData("Mehr unter www.firma.net/karriere")]
    [InlineData("Bewerbung über https://jobs.firma.net?id=1")]
    [InlineData("Kontakt: Max.Muster@beispiel.NET.")]
    public void Mail_addresses_and_links_do_not_count(string description)
    {
        Assert.Equal(
            new PostingFilter(FilterReason.MissingRequiredWord),
            PostingFilters.Check(Posting("Backend Developer", description), Profile(required: [".NET"])));
        Assert.Null(PostingFilters.Check(Posting("Backend Developer", description), Profile(excluded: [".net"])));
    }

    [Theory]
    [InlineData("Wir nutzen ASP.NET Core, Mail an info@firma.de")]
    [InlineData("Erfahrung mit .NET 8 (siehe www.firma.de)")]
    public void Words_next_to_addresses_still_count(string description)
    {
        Assert.Null(PostingFilters.Check(Posting("Backend Developer", description), Profile(required: [".NET"])));
    }

    [Theory]
    [InlineData(31.4, 30, "31")]
    [InlineData(80, 50, "80")]
    public void Postings_beyond_the_radius_are_dismissed(double distance, int radius, string detail)
    {
        Assert.Equal(new PostingFilter(FilterReason.OutsideRadius, detail), PostingFilters.Check(Posting(distance: distance), Profile(radius: radius)));
    }

    [Theory]
    [InlineData(null, 30)]
    [InlineData(30.0, 30)]
    [InlineData(500.0, null)]
    public void Radius_only_counts_when_both_are_known(double? distance, int? radius)
    {
        Assert.Null(PostingFilters.Check(Posting(distance: distance), Profile(radius: radius)));
    }
}
