using JobTrail.Domain.Common;
using JobTrail.Domain.CoverLetters;

namespace JobTrail.Domain.Tests.CoverLetters;

public class CoverLetterProfileTests
{
    [Fact]
    public void Texts_are_trimmed_and_empty_ones_are_null()
    {
        var profile = new CoverLetterProfile(new CoverLetterProfileDetails(" CV text ", "  ", null));

        Assert.Equal(new CoverLetterProfileDetails("CV text", null, null), profile.Details);
    }

    [Theory]
    [InlineData(CoverLetterProfile.MaxCvLength + 1, 0, 0)]
    [InlineData(0, CoverLetterProfile.MaxGuidanceLength + 1, 0)]
    [InlineData(0, 0, CoverLetterProfile.MaxSampleLetterLength + 1)]
    public void Too_long_texts_are_rejected(int cv, int guidance, int sample)
    {
        var profile = new CoverLetterProfile(new CoverLetterProfileDetails("CV", null, null));

        var e = Assert.Throws<DomainException>(() => profile.Update(
            new CoverLetterProfileDetails(new string('a', cv), new string('b', guidance), new string('c', sample))));

        Assert.Equal(DomainErrorCodes.OutOfRange, e.Code);
        Assert.Equal("CV", profile.Cv);
    }
}
