using JobTrail.Api.Tests.CoverLetters;
using JobTrail.Application.Common;
using JobTrail.Application.Pdf;
using JobTrail.Infrastructure.Pdf;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Writer;

namespace JobTrail.Api.Tests.Documents;

public class PdfPigMergerTests
{
    private static readonly PdfMetadata Metadata = new("Bewerbung", "Erika Beispiel", string.Empty);

    [Fact]
    public void Links_are_kept()
    {
        var builder = new PdfDocumentBuilder();
        var page = builder.AddPage(PageSize.A4);
        page.AddText("Profil", 11, new PdfPoint(85, 700), builder.AddTrueTypeFont(CoverLetterTestFiles.Font));
        page.AddLink("https://example.org/erika", new PdfRectangle(85, 695, 150, 712));

        var merged = new PdfPigMerger().Merge(
            [new PdfPart("a.pdf", CoverLetterTestFiles.Template("Anschreiben", "x")), new PdfPart("cv.pdf", builder.Build())], Metadata);

        using var pdf = PdfDocument.Open(merged);
        Assert.Equal(2, pdf.NumberOfPages);
        Assert.Equal("https://example.org/erika", Assert.Single(pdf.GetPage(2).GetHyperlinks()).Uri);
    }

    [Fact]
    public void Unreadable_part_is_named()
    {
        var e = Assert.Throws<UnprocessableException>(() => new PdfPigMerger().Merge([new PdfPart("kaputt.pdf", "%PDF"u8.ToArray())], Metadata));

        Assert.Equal((PdfErrorCodes.MergeFailed, "kaputt.pdf"), (e.Code, e.Details["file"]));
    }
}
