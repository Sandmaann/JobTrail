using JobTrail.Application.Common;
using JobTrail.Application.Pdf;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Writer;

namespace JobTrail.Infrastructure.Pdf;

/// <summary>Merges PDFs with PdfPig (Apache-2.0).</summary>
internal sealed class PdfPigMerger : IPdfMerger
{
    public byte[] Merge(IReadOnlyList<PdfPart> parts, PdfMetadata metadata)
    {
        var builder = new PdfDocumentBuilder();
        builder.DocumentInformation.Producer = null!; // null leaves the entry out
        builder.DocumentInformation.Creator = null!;
        builder.DocumentInformation.Title = metadata.Title;
        builder.DocumentInformation.Author = metadata.Author;
        builder.DocumentInformation.Subject = metadata.Subject;
        var open = new List<PdfDocument>();
        try
        {
            foreach (var part in parts)
            {
                AddPages(builder, part, open);
            }

            return PdfPigTemplateEngine.Guarded(PdfErrorCodes.MergeFailed, "The PDFs cannot be merged.", builder.Build);
        }
        finally
        {
            open.ForEach(d => d.Dispose());
        }
    }

    private static void AddPages(PdfDocumentBuilder builder, PdfPart part, List<PdfDocument> open)
    {
        try
        {
            var document = PdfDocument.Open(part.Content.ToArray());
            open.Add(document);
            for (var number = 1; number <= document.NumberOfPages; number++)
            {
                builder.AddPage(document, number);
            }
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            throw new UnprocessableException(PdfErrorCodes.MergeFailed, $"{part.Name} cannot be merged.")
            {
                Details = new Dictionary<string, object> { ["file"] = part.Name },
            };
        }
    }
}
