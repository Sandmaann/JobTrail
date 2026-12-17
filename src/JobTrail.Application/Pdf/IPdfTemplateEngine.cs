namespace JobTrail.Application.Pdf;

/// <summary>An RGB colour.</summary>
public readonly record struct PdfColor(byte Red, byte Green, byte Blue)
{
    /// <summary>Reads <c>#rrggbb</c>.</summary>
    public static PdfColor Parse(string hex)
    {
        var bytes = Convert.FromHexString(hex.AsSpan(1));
        return new PdfColor(bytes[0], bytes[1], bytes[2]);
    }
}

/// <summary>What PDF viewers show as document properties.</summary>
public sealed record PdfMetadata(string Title, string Author, string Subject);

/// <summary>
/// Writes text and images onto a page of an existing PDF. The only place that knows the PDF library, so it can be
/// replaced: everything about the layout is decided by the callers.
/// </summary>
public interface IPdfTemplateEngine
{
    /// <summary>
    /// Opens the first page of <paramref name="templatePdf"/> as background. When <paramref name="placeholder"/> is given,
    /// this text is taken out of the page (not just covered).
    /// </summary>
    /// <exception cref="Common.UnprocessableException">
    /// Not a readable PDF, or the placeholder is missing or cannot be removed (<see cref="PdfErrorCodes"/>).
    /// </exception>
    IPdfTemplatePage Open(ReadOnlyMemory<byte> templatePdf, string? placeholder);
}

/// <summary>The page being written. Distances are in points from the left and top edge; text is placed by its baseline.</summary>
public interface IPdfTemplatePage : IDisposable
{
    double Width { get; }

    double Height { get; }

    /// <summary>Embeds a TrueType font.</summary>
    /// <exception cref="Common.UnprocessableException">The font cannot be used (<see cref="PdfErrorCodes.InvalidFont"/>).</exception>
    IPdfFont AddFont(ReadOnlyMemory<byte> trueTypeFont);

    void DrawText(string text, IPdfFont font, double size, PdfColor color, double x, double baseline);

    void DrawPng(ReadOnlyMemory<byte> png, double x, double top, double width, double height);

    /// <summary>The finished PDF. Contains no hint at the tool it was made with.</summary>
    byte[] Save(PdfMetadata metadata);
}

/// <summary>A font embedded in a page.</summary>
public interface IPdfFont
{
    /// <summary>Width of the text in points; all its characters must be in the font.</summary>
    double Measure(string text, double size);

    /// <summary>The characters of <paramref name="text"/> that are not in the font, each once.</summary>
    IReadOnlyList<string> MissingCharacters(string text);
}

/// <summary>Stable codes of the PDF errors.</summary>
public static class PdfErrorCodes
{
    public const string InvalidTemplate = "pdf_template_invalid";
    public const string PlaceholderNotFound = "pdf_placeholder_not_found";
    public const string PlaceholderNotRemovable = "pdf_placeholder_not_removable";
    public const string InvalidFont = "pdf_font_invalid";
    public const string MissingCharacters = "pdf_missing_characters";
    public const string TitleTooLong = "pdf_title_too_long";
    public const string TextTooLong = "pdf_text_too_long";
    public const string MergeFailed = "pdf_merge_failed";
}
