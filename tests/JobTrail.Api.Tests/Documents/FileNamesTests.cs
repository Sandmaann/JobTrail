using JobTrail.Application.Documents;

namespace JobTrail.Api.Tests.Documents;

public sealed class FileNamesTests
{
    [Theory]
    [InlineData("Muster GmbH", "Muster GmbH")]
    [InlineData("Müller & Söhne", "Müller & Söhne")]
    [InlineData("A/B: C*D?", "A_B_ C_D_")]
    [InlineData("  viel   Platz \t hier  ", "viel Platz hier")]
    [InlineData("..\\..\\etc", "_.._etc")]
    [InlineData("Ende.", "Ende")]
    [InlineData("CON", "_CON")]
    [InlineData("nul.txt", "_nul.txt")]
    [InlineData("", "Dokument")]
    [InlineData("...", "Dokument")]
    public void Names_are_made_safe(string input, string expected) => Assert.Equal(expected, FileNames.Sanitize(input));

    [Fact]
    public void Long_names_are_cut() => Assert.Equal(FileNames.MaxLength, FileNames.Sanitize(new string('a', 300)).Length);
}
