using JobTrail.Application.Common;
using JobTrail.Application.CoverLetters;
using JobTrail.Application.Pdf;
using JobTrail.Domain.CoverLetters;

namespace JobTrail.Application.Tests.CoverLetters;

public class CoverLetterPdfLayouterTests
{
    private const double Mm = 72 / 25.4;

    // 10 mm margins and a 10 pt font: every character of the fake font is 5 pt wide
    private static readonly CoverLetterLayoutSettings Settings = new()
    {
        SenderName = "Erika Beispiel",
        Place = "Musterstadt",
        LeftMargin = 10,
        RightMargin = 10,
        TitlePosition = 20,
        DatePosition = 50,
        BottomMargin = 10,
        TitleSize = 20,
        TextSize = 10,
        LineHeight = 16,
        ParagraphSpacing = 26,
        SignatureHeight = 10,
    };

    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 73, 72, 68, 82, 0, 0, 0, 200, 0, 0, 0, 50];

    [Fact]
    public void Letter_is_placed_from_top_to_bottom()
    {
        var engine = Render("Hallo,\n\nerster Absatz\n\nzweiter Absatz\n\nViele Grüße\nErika Beispiel");

        Assert.Equal(
            ["Anschreiben", "Musterstadt, 17.12.2026", "Bewerbung", "Hallo,", "erster Absatz", "zweiter Absatz", "Viele Grüße", "Erika Beispiel"],
            engine.Texts.Select(t => t.Text));
        Assert.All(engine.Texts, t => Assert.Equal(10 * Mm, t.X, 3));
        var date = 50 * Mm;
        double[] expected = [20 * Mm, date, date + 34, date + 58, date + 84, date + 110, date + 142, date + 174];
        Assert.Equal(expected, engine.Texts.Select(t => t.Baseline), (a, b) => Math.Abs(a - b) < 0.001);
        Assert.Equal(["title", "body", "bold", "body", "body", "body", "body", "body"], engine.Texts.Select(t => t.Font));
        Assert.Equal(new PdfMetadata("Anschreiben", "Erika Beispiel", "Bewerbung"), engine.Metadata);
    }

    [Theory]
    [InlineData("Hallo,\n\nText\n\nGruß\n\nerika beispiel\n")]
    [InlineData("Hallo,\r\n\r\nText\r\n\r\nGruß\r\nErika  Beispiel")]
    [InlineData("Hallo,\n\nText\n\nGruß")]
    public void Name_is_written_exactly_once(string text)
    {
        var engine = Render(text);

        Assert.Equal(["Hallo,", "Text", "Gruß", "Erika Beispiel"], engine.Texts.Skip(3).Select(t => t.Text));
    }

    [Fact]
    public void Long_lines_are_wrapped_at_spaces_within_the_margins()
    {
        var engine = Render(string.Join(' ', Enumerable.Repeat("Wort", 60)));

        var lines = engine.Texts.Skip(3).SkipLast(1).ToList();
        Assert.True(lines.Count > 1);
        Assert.All(lines, l => Assert.True(l.Text.Length * 5 <= engine.Width - (20 * Mm)));
        Assert.Equal(60, lines.Sum(l => l.Text.Split(' ').Length));
    }

    [Fact]
    public void Word_longer_than_a_line_is_cut()
    {
        var engine = Render(new string('x', 250));

        Assert.Equal(new string('x', 250), string.Concat(engine.Texts.Skip(3).SkipLast(1).Select(t => t.Text)));
    }

    [Fact]
    public void Paragraphs_move_together_before_the_text_is_too_long()
    {
        // 20 paragraphs of one line: at 26 pt too long for the page, at 20 pt they fit
        var text = string.Join("\n\n", Enumerable.Range(1, 20).Select(i => $"Absatz {i}"));
        const double height = 720;

        var engine = Render(text, height: height);

        var paragraphs = engine.Texts.Where(t => t.Text.StartsWith("Absatz", StringComparison.Ordinal)).Select(t => t.Baseline).ToList();
        var distance = paragraphs[1] - paragraphs[0];
        Assert.InRange(distance, 20, 25.9);
        Assert.Equal(height - (10 * Mm), engine.Texts[^1].Baseline, 2);
        Assert.All(engine.Texts.Skip(1), t => Assert.Equal(10, t.Size));
    }

    [Fact]
    public void Too_long_text_is_rejected_with_the_number_of_lines()
    {
        var text = string.Join("\n", Enumerable.Range(1, 60).Select(i => $"Zeile {i}"));

        var e = Assert.Throws<UnprocessableException>(() => Render(text));

        // 59 line steps and 2 to the name, from 200 pt to 814 pt: 38.35 steps fit
        Assert.Equal(PdfErrorCodes.TextTooLong, e.Code);
        Assert.Equal(23, e.Details["lines"]);
    }

    [Fact]
    public void Long_title_shrinks_a_little_and_is_rejected_beyond()
    {
        var width = 595 - (20 * Mm);

        var engine = Render("Hallo", title: new string('t', 60));

        Assert.Equal(width, engine.Texts[0].Size / 2 * 60, 3);
        Assert.Equal(PdfErrorCodes.TitleTooLong, Assert.Throws<UnprocessableException>(() => Render("Hallo", title: new string('t', 80))).Code);
    }

    [Fact]
    public void Characters_missing_in_the_font_are_reported_once()
    {
        var e = Assert.Throws<UnprocessableException>(() => Render("Grüße aus 日本, 日"));

        Assert.Equal(PdfErrorCodes.MissingCharacters, e.Code);
        Assert.Equal("日 本", e.Details["characters"]);
    }

    [Fact]
    public void Signature_is_placed_next_to_the_name_in_its_proportions()
    {
        var engine = Render("Hallo", signature: Png);

        var image = Assert.Single(engine.Images);
        var name = engine.Texts[^1];
        Assert.Equal(10 * Mm, image.Height, 3);
        Assert.Equal(40 * Mm, image.Width, 3);
        Assert.Equal(name.X + ("Erika Beispiel".Length * 5) + 14, image.X, 3);
        Assert.InRange(name.Baseline, image.Top, image.Top + image.Height);
    }

    private static FakeEngine Render(string text, string title = "Anschreiben", byte[]? signature = null, double height = 842)
    {
        var engine = new FakeEngine(595, height);
        CoverLetterPdfLayouter.Render(
            engine,
            Settings,
            new CoverLetterLayoutContents([], "title"u8.ToArray(), "body"u8.ToArray(), "bold"u8.ToArray(), signature),
            new CoverLetterContent(title, "Bewerbung", new DateOnly(2026, 12, 17), text));
        return engine;
    }

    private sealed record DrawnText(string Text, string Font, double Size, double X, double Baseline);

    private sealed record DrawnImage(double X, double Top, double Width, double Height);

    /// <summary>Records what is drawn; fonts are half as wide as high and lack Japanese characters.</summary>
    private sealed class FakeEngine(double width, double height) : IPdfTemplateEngine, IPdfTemplatePage
    {
        public List<DrawnText> Texts { get; } = [];

        public List<DrawnImage> Images { get; } = [];

        public PdfMetadata? Metadata { get; private set; }

        public double Width => width;

        public double Height => height;

        public IPdfTemplatePage Open(ReadOnlyMemory<byte> templatePdf, string? placeholder) => this;

        public IPdfFont AddFont(ReadOnlyMemory<byte> trueTypeFont) => new FakeFont(System.Text.Encoding.ASCII.GetString(trueTypeFont.Span));

        public void DrawText(string text, IPdfFont font, double size, PdfColor color, double x, double baseline) =>
            Texts.Add(new DrawnText(text, ((FakeFont)font).Name, size, x, baseline));

        public void DrawPng(ReadOnlyMemory<byte> png, double x, double top, double width, double height) =>
            Images.Add(new DrawnImage(x, top, width, height));

        public byte[] Save(PdfMetadata metadata)
        {
            Metadata = metadata;
            return [];
        }

        public void Dispose()
        {
        }
    }

    private sealed record FakeFont(string Name) : IPdfFont
    {
        public double Measure(string text, double size) => text.Length * size / 2;

        public IReadOnlyList<string> MissingCharacters(string text) =>
            [.. text.Where(c => c > 0x3000).Distinct().Select(c => c.ToString())];
    }
}
