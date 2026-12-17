using System.Text;
using JobTrail.Application.Common;
using JobTrail.Application.Pdf;
using JobTrail.Infrastructure.Pdf;
using UglyToad.PdfPig;

namespace JobTrail.Api.Tests.CoverLetters;

public class PdfPigTemplateEngineTests
{
    private static readonly PdfColor Black = new(0, 0, 0);
    private readonly PdfPigTemplateEngine _engine = new();

    [Fact]
    public void Text_is_added_and_the_template_is_kept()
    {
        using var page = _engine.Open(CoverLetterTestFiles.Template("Anschreiben FIRMA", "kontakt@example.org"), null);
        page.DrawText("Grüße", page.AddFont(CoverLetterTestFiles.Font), 11, Black, 85, 200);

        using var pdf = PdfDocument.Open(page.Save(new PdfMetadata("Titel", "Erika Beispiel", "Betreff")));

        var result = pdf.GetPage(1);
        Assert.Equal(1, pdf.NumberOfPages);
        Assert.Contains("Anschreiben FIRMA", result.Text, StringComparison.Ordinal);
        Assert.Contains("kontakt@example.org", result.Text, StringComparison.Ordinal);
        Assert.Contains("Grüße", result.Text, StringComparison.Ordinal);
        Assert.NotEmpty(result.Paths);
        var first = result.Letters.First(l => l.Value == "G");
        Assert.Equal(85, first.StartBaseLine.X, 1);
        Assert.Equal(result.Height - 200, first.StartBaseLine.Y, 1);
    }

    [Fact]
    public void Placeholder_is_removed_from_the_page_and_nothing_else()
    {
        using var page = _engine.Open(CoverLetterTestFiles.Template("Anschreiben FIRMA", "kontakt@example.org"), " Anschreiben  FIRMA ");

        var bytes = page.Save(new PdfMetadata("Titel", "Erika Beispiel", "Betreff"));

        using var pdf = PdfDocument.Open(bytes);
        Assert.DoesNotContain("FIRMA", pdf.GetPage(1).Text, StringComparison.Ordinal);
        Assert.Contains("kontakt@example.org", pdf.GetPage(1).Text, StringComparison.Ordinal);
        Assert.NotEmpty(pdf.GetPage(1).Paths);
    }

    [Theory]
    [InlineData("Nicht da", PdfErrorCodes.PlaceholderNotFound)]
    [InlineData("FIRMA", PdfErrorCodes.PlaceholderNotRemovable)]
    public void Placeholder_that_is_missing_or_part_of_other_text_is_an_error(string placeholder, string code)
    {
        var template = CoverLetterTestFiles.Template("Anschreiben FIRMA", "kontakt@example.org");

        Assert.Equal(code, Assert.Throws<UnprocessableException>(() => _engine.Open(template, placeholder)).Code);
    }

    [Fact]
    public void Metadata_is_set_without_a_hint_at_the_tool()
    {
        using var page = _engine.Open(CoverLetterTestFiles.Template("Anschreiben FIRMA", "x"), null);

        var bytes = page.Save(new PdfMetadata("Bewerbung für Köln", "Erika Beispiel", "Betreff"));

        using var pdf = PdfDocument.Open(bytes);
        Assert.Equal(("Bewerbung für Köln", "Erika Beispiel", "Betreff"), (pdf.Information.Title, pdf.Information.Author, pdf.Information.Subject));
        Assert.True(string.IsNullOrEmpty(pdf.Information.Producer));
        Assert.True(string.IsNullOrEmpty(pdf.Information.Creator));
        Assert.False(pdf.TryGetXmpMetadata(out _));
        var raw = Encoding.Latin1.GetString(bytes);
        Assert.DoesNotContain("PdfPig", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("UglyToad", raw, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Font_measures_text_and_reports_missing_characters()
    {
        using var page = _engine.Open(CoverLetterTestFiles.Template("Anschreiben FIRMA", "x"), null);
        var font = page.AddFont(CoverLetterTestFiles.Font);

        Assert.Equal(20, font.Measure("äb c", 10), 3);
        Assert.Equal(["日", "本"], font.MissingCharacters("Grüße 日本日"));
    }

    [Fact]
    public void Font_that_cannot_be_embedded_is_an_error_not_a_crash()
    {
        using var page = _engine.Open(CoverLetterTestFiles.Template("Anschreiben FIRMA", "x"), null);
        page.DrawText("Text", page.AddFont(CoverLetterTestFiles.MonospacedFont), 11, Black, 85, 200);

        var e = Assert.Throws<UnprocessableException>(() => page.Save(new PdfMetadata("Titel", "Erika Beispiel", "Betreff")));

        Assert.Equal(PdfErrorCodes.InvalidFont, e.Code);
    }

    [Fact]
    public void Broken_template_and_font_are_errors()
    {
        var template = Assert.Throws<UnprocessableException>(() => _engine.Open("%PDF-1.7 broken"u8.ToArray(), null));
        using var page = _engine.Open(CoverLetterTestFiles.Template("Anschreiben FIRMA", "x"), null);
        var font = Assert.Throws<UnprocessableException>(() => page.AddFont(new byte[] { 0, 1, 0, 0, 0, 0 }));

        Assert.Equal((PdfErrorCodes.InvalidTemplate, PdfErrorCodes.InvalidFont), (template.Code, font.Code));
    }
}
