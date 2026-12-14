using JobTrail.Domain.Common;
using JobTrail.Domain.Search;

namespace JobTrail.Domain.Tests.Search;

public class SearchProfileTests
{
    private static SearchProfileDetails Details(
        IReadOnlyList<string>? terms = null, int? radius = null, IReadOnlyList<string>? excluded = null, string? profile = null) =>
        new(terms ?? [], " Example City ", radius, [], excluded ?? [], profile);

    [Fact]
    public void Words_are_trimmed_without_empty_entries_and_duplicates()
    {
        var profile = new SearchProfile(Details(terms: [" Backend Developer ", "", "backend developer", "  ", ".NET"]));

        Assert.Equal(["Backend Developer", ".NET"], profile.SearchTerms);
        Assert.Equal("Example City", profile.Location);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(201)]
    public void Radius_must_be_between_0_and_200(int radius)
    {
        var error = Assert.Throws<DomainException>(() => new SearchProfile(Details(radius: radius)));

        Assert.Equal(DomainErrorCodes.OutOfRange, error.Code);
    }

    [Fact]
    public void Too_many_words_are_rejected()
    {
        var words = Enumerable.Range(0, SearchProfile.MaxWords + 1).Select(i => $"word{i}").ToList();

        var error = Assert.Throws<DomainException>(() => new SearchProfile(Details(excluded: words)));

        Assert.Equal(DomainErrorCodes.OutOfRange, error.Code);
    }

    [Fact]
    public void Too_long_profile_text_is_rejected()
    {
        var error = Assert.Throws<DomainException>(() => new SearchProfile(Details(profile: new string('x', SearchProfile.MaxProfileLength + 1))));

        Assert.Equal(DomainErrorCodes.OutOfRange, error.Code);
    }

    [Fact]
    public void Update_replaces_all_fields()
    {
        var profile = new SearchProfile(Details(terms: ["Backend Developer"], radius: 30, profile: "C# and Angular"));

        profile.Update(new SearchProfileDetails(["Data Engineer"], null, null, ["Python"], ["Praktikum"], null));

        Assert.Equal(["Data Engineer"], profile.SearchTerms);
        Assert.Equal(["Python"], profile.RequiredWords);
        Assert.Equal(["Praktikum"], profile.ExcludedWords);
        Assert.Equal(((string?)null, (int?)null, (string?)null), (profile.Location, profile.RadiusKm, profile.Profile));
    }
}
