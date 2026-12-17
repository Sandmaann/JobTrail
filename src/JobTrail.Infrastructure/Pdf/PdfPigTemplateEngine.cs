using System.Text;
using JobTrail.Application.Common;
using JobTrail.Application.Documents;
using JobTrail.Application.Pdf;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Graphics.Operations;
using UglyToad.PdfPig.Graphics.Operations.TextShowing;
using UglyToad.PdfPig.Writer;

namespace JobTrail.Infrastructure.Pdf;

/// <summary>Writes on template pages with PdfPig (Apache-2.0).</summary>
internal sealed class PdfPigTemplateEngine : IPdfTemplateEngine
{
    public IPdfTemplatePage Open(ReadOnlyMemory<byte> templatePdf, string? placeholder)
    {
        var bytes = templatePdf.ToArray();
        return Guarded<IPdfTemplatePage>(PdfErrorCodes.InvalidTemplate, "The template PDF cannot be read.", () =>
        {
            using var document = PdfDocument.Open(bytes);
            var source = document.GetPage(1);
            var search = Compact(placeholder ?? string.Empty);
            var removed = search.Length == 0 ? [] : FindPlaceholder(source, search);
            return removed.Count == 0 || OnlyPlaceholderRemoved(source, removed)
                ? new PdfPigTemplatePage(source, removed)
                : throw NotRemovable();
        });
    }

    /// <summary>Runs library code and turns its failures (many exception types on broken files) into one problem.</summary>
    internal static T Guarded<T>(string code, string message, Func<T> action)
    {
        try
        {
            return action();
        }
        catch (Exception e) when (e is not (UnprocessableException or OutOfMemoryException))
        {
            throw new UnprocessableException(code, message);
        }
    }

    /// <summary>The text operations (counted from 0) that write the placeholder and nothing else.</summary>
    private static HashSet<int> FindPlaceholder(Page page, string search)
    {
        var letters = page.Letters.Where(l => !string.IsNullOrWhiteSpace(l.Value)).ToList();
        var start = string.Concat(letters.Select(l => l.Value)).IndexOf(search, StringComparison.Ordinal);
        if (start < 0)
        {
            throw new UnprocessableException(PdfErrorCodes.PlaceholderNotFound, "The placeholder title was not found in the template.");
        }

        // a letter can stand for more than one character (ligatures)
        var position = 0;
        var inside = new HashSet<int>();
        var outside = new HashSet<int>();
        foreach (var letter in letters)
        {
            var end = position + letter.Value.Length;
            (position < start + search.Length && end > start ? inside : outside).Add(letter.TextSequence);
            position = end;
        }

        if (inside.Overlaps(outside))
        {
            throw NotRemovable();
        }

        var first = page.Letters.Min(l => l.TextSequence);
        return [.. inside.Select(s => s - first)];
    }

    /// <summary>
    /// Reads the changed page again: everything but the placeholder must still be there. Guards against pages whose
    /// text operations are counted differently, e.g. because part of the text is in a form.
    /// </summary>
    private static bool OnlyPlaceholderRemoved(Page source, HashSet<int> removed)
    {
        var first = source.Letters.Min(l => l.TextSequence);
        var expected = Compact(string.Concat(source.Letters.Where(l => !removed.Contains(l.TextSequence - first)).Select(l => l.Value)));
        using var page = new PdfPigTemplatePage(source, removed);
        using var changed = PdfDocument.Open(page.Build());
        return Compact(string.Concat(changed.GetPage(1).Letters.Select(l => l.Value))) == expected;
    }

    private static string Compact(string text) => string.Concat(text.Where(c => !char.IsWhiteSpace(c)));

    private static UnprocessableException NotRemovable() =>
        new(PdfErrorCodes.PlaceholderNotRemovable, "The placeholder title cannot be removed from the template.");
}

internal sealed class PdfPigTemplatePage : IPdfTemplatePage
{
    private readonly PdfDocumentBuilder _document = new();
    private readonly PdfPageBuilder _page;

    /// <summary>Copies the page without the given text operations.</summary>
    public PdfPigTemplatePage(Page source, HashSet<int> removedShows)
    {
        _document.DocumentInformation.Producer = null!; // null leaves the entry out
        _document.DocumentInformation.Creator = null!;
        _page = _document.AddPage(source.Width, source.Height);
        _page.CopyFrom(source);
        if (removedShows.Count > 0)
        {
            var operations = _page.CurrentStream.Operations;
            var removed = operations.Where(IsShow).Where((_, i) => removedShows.Contains(i))
                .ToHashSet<object>(ReferenceEqualityComparer.Instance);
            operations.RemoveAll(removed.Contains);
        }

        _page.NewContentStreamAfter();
    }

    public double Width => _page.PageSize.Width;

    public double Height => _page.PageSize.Height;

    public IPdfFont AddFont(ReadOnlyMemory<byte> trueTypeFont) =>
        PdfPigTemplateEngine.Guarded<IPdfFont>(PdfErrorCodes.InvalidFont, "The font cannot be used.", () =>
        {
            var bytes = trueTypeFont.ToArray();
            return _document.CanUseTrueTypeFont(bytes, out var reasons)
                ? new PdfPigFont(_page, _document.AddTrueTypeFont(bytes))
                : throw new UnprocessableException(PdfErrorCodes.InvalidFont, string.Join(' ', reasons));
        });

    public void DrawText(string text, IPdfFont font, double size, PdfColor color, double x, double baseline)
    {
        if (text.Length == 0)
        {
            return;
        }

        _page.SetTextAndFillColor(color.Red, color.Green, color.Blue);
        _page.AddText(text, size, new PdfPoint(x, Height - baseline), ((PdfPigFont)font).Font);
    }

    public void DrawPng(ReadOnlyMemory<byte> png, double x, double top, double width, double height) =>
        PdfPigTemplateEngine.Guarded(DocumentFileTypes.InvalidFileCode, "The image cannot be read.", () =>
            _page.AddPng(png.ToArray(), new PdfRectangle(x, Height - top - height, x + width, Height - top)));

    public byte[] Save(PdfMetadata metadata)
    {
        _document.DocumentInformation.Title = metadata.Title;
        _document.DocumentInformation.Author = metadata.Author;
        _document.DocumentInformation.Subject = metadata.Subject;

        // fonts are embedded here; PdfPig fails on some, e.g. when all characters have the same width
        return PdfPigTemplateEngine.Guarded(PdfErrorCodes.InvalidFont, "A font cannot be embedded.", Build);
    }

    /// <summary>
    /// Does not dispose the builder: that would finish the document first and could hide the error that led here.
    /// It only holds memory.
    /// </summary>
    public void Dispose()
    {
    }

    internal byte[] Build() => _document.Build();

    private static bool IsShow(IGraphicsStateOperation operation) =>
        operation is ShowText or ShowTextsWithPositioning or MoveToNextLineShowText or MoveToNextLineShowTextWithSpacing;
}

internal sealed class PdfPigFont(PdfPageBuilder page, PdfDocumentBuilder.AddedFont font) : IPdfFont
{
    private static readonly PdfPoint Origin = new(0, 0);

    public PdfDocumentBuilder.AddedFont Font { get; } = font;

    public double Measure(string text, double size) =>
        text.Length == 0 ? 0 : page.MeasureText(text, size, Origin, Font)[^1].EndBaseLine.X;

    public IReadOnlyList<string> MissingCharacters(string text) =>
        [.. text.EnumerateRunes().Distinct().Where(r => !Contains(r)).Select(r => r.ToString())];

    private bool Contains(Rune character)
    {
        try
        {
            page.MeasureText(character.ToString(), 10, Origin, Font);
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }
}
