namespace JobTrail.Application.Pdf;

/// <summary>A PDF to merge; the name is used in error messages.</summary>
public sealed record PdfPart(string Name, ReadOnlyMemory<byte> Content);

/// <summary>Puts PDFs into one file. Like <see cref="IPdfTemplateEngine"/>, it hides the PDF library.</summary>
public interface IPdfMerger
{
    /// <summary>All pages in the given order, with their links. Contains no hint at the tool it was made with.</summary>
    /// <exception cref="Common.UnprocessableException">A part cannot be read (<see cref="PdfErrorCodes.MergeFailed"/>).</exception>
    byte[] Merge(IReadOnlyList<PdfPart> parts, PdfMetadata metadata);
}
