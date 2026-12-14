using JobTrail.Domain.Postings;

namespace JobTrail.Domain.Tests.Postings;

public class PostingMatchTests
{
    [Theory]
    [InlineData("Backend Developer (m/w/d)", "backend developer")]
    [InlineData("Backend Developer m/w/d", "backend developer")]
    [InlineData("Backend-Developer (w/m/d)", "backend developer")]
    [InlineData("Backend Developer (all genders)", "backend developer")]
    [InlineData("Backend Developer (gn*)", "backend developer")]
    [InlineData("  BACKEND   Developer  (d/m/w) ", "backend developer")]
    [InlineData("Softwareentwickler:in", "softwareentwickler")]
    [InlineData("Softwareentwickler*in .NET", "softwareentwickler net")]
    [InlineData("Softwareentwickler/-in", "softwareentwickler")]
    [InlineData("Softwareentwickler/in (m/w/d)", "softwareentwickler")]
    [InlineData("Senior Developer – Cloud", "senior developer cloud")]
    public void Titles_ignore_case_gender_notes_and_punctuation(string title, string expected)
    {
        Assert.Equal(expected, PostingMatch.NormalizeTitle(title));
    }

    [Theory]
    [InlineData("10115 Example City", "Example City", true)]
    [InlineData("Example City", "example-city", true)]
    [InlineData(null, "Example City", true)]
    [InlineData("Example City", "Sample Town", false)]
    public void Places_ignore_postcodes_and_a_missing_place_matches(string? place, string? other, bool same)
    {
        Assert.Equal(same, PostingMatch.IsSameJob("Developer", place, "Developer (m/w/d)", other));
    }

    [Fact]
    public void Different_titles_are_different_jobs()
    {
        Assert.False(PostingMatch.IsSameJob("Backend Developer", "Example City", "Frontend Developer", "Example City"));
        Assert.False(PostingMatch.IsSameJob("Developer", null, "Senior Developer", null));
    }
}
