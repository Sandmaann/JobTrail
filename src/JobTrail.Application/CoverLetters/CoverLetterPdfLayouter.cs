using JobTrail.Application.Common;
using JobTrail.Application.Pdf;
using JobTrail.Domain.CoverLetters;

namespace JobTrail.Application.CoverLetters;

/// <summary>The contents of the uploaded layout files.</summary>
internal sealed record CoverLetterLayoutContents(byte[] Template, byte[] TitleFont, byte[] BodyFont, byte[] BoldFont, byte[]? Signature);

/// <summary>What is written; <paramref name="Text"/> runs from the salutation to the closing, with or without the name.</summary>
internal sealed record CoverLetterContent(string Title, string Subject, DateOnly Date, string Text);

/// <summary>
/// Places a cover letter on the template: title, date, subject, text, closing, name with the signature next to it.
/// The text has to fit on the page: paragraphs may move together a little, the font never gets smaller.
/// </summary>
internal static class CoverLetterPdfLayouter
{
    private const double PointsPerMillimetre = 72 / 25.4;

    /// <summary>A long title may shrink to this share of its size before it is rejected.</summary>
    private const double MinTitleScale = 0.75;

    // in line heights
    private const double SubjectDistance = 2.125;
    private const double SalutationDistance = 1.5;
    private const double MinParagraphDistance = 1.25;
    private const double ClosingDistance = 2;
    private const double NameDistance = 2;

    /// <summary>Space between the name and the signature, in points.</summary>
    private const double SignatureGap = 14;

    public static byte[] Render(
        IPdfTemplateEngine engine, CoverLetterLayoutSettings settings, CoverLetterLayoutContents files, CoverLetterContent content)
    {
        var name = settings.SenderName ?? throw new ArgumentException("The sender name is missing.", nameof(settings));
        using var page = engine.Open(files.Template, settings.PlaceholderTitle);
        var titleFont = page.AddFont(files.TitleFont);
        var bodyFont = page.AddFont(files.BodyFont);
        var boldFont = page.AddFont(files.BoldFont);

        var title = SingleLine(content.Title);
        var subject = SingleLine(content.Subject);
        var dateText = content.Date.ToString("dd.MM.yyyy", System.Globalization.CultureInfo.InvariantCulture);
        var date = settings.Place is { } place ? $"{place}, {dateText}" : dateText;
        var blocks = Blocks(content.Text, name);
        CheckCharacters(titleFont, title);
        CheckCharacters(boldFont, subject);
        CheckCharacters(bodyFont, string.Concat([date, name, .. blocks.SelectMany(b => b)]));

        var left = settings.LeftMargin * PointsPerMillimetre;
        var width = page.Width - left - (settings.RightMargin * PointsPerMillimetre);
        if (width < settings.TextSize * 10)
        {
            throw new UnprocessableException(PdfErrorCodes.TextTooLong, "The margins leave no room for the text.");
        }

        var titleSize = TitleSize(titleFont, title, settings.TitleSize, width);
        var subjectLines = Wrap(subject, boldFont, settings.TextSize, width);
        var paragraphs = blocks.Select(b => b.SelectMany(l => Wrap(l, bodyFont, settings.TextSize, width)).ToList()).ToList();

        var lineHeight = settings.LineHeight;
        var salutation = (settings.DatePosition * PointsPerMillimetre)
            + (SubjectDistance * lineHeight) + ((subjectLines.Count - 1) * lineHeight) + (SalutationDistance * lineHeight);
        var distance = ParagraphDistance(page.Height - (settings.BottomMargin * PointsPerMillimetre) - salutation, paragraphs, settings);

        var titleColor = PdfColor.Parse(settings.TitleColor);
        var textColor = PdfColor.Parse(settings.TextColor);
        page.DrawText(title, titleFont, titleSize, titleColor, left, settings.TitlePosition * PointsPerMillimetre);
        var y = settings.DatePosition * PointsPerMillimetre;
        page.DrawText(date, bodyFont, settings.TextSize, textColor, left, y);
        y += SubjectDistance * lineHeight;
        DrawLines(subjectLines, boldFont);
        y += SalutationDistance * lineHeight;
        for (var i = 0; i < paragraphs.Count; i++)
        {
            if (i > 0)
            {
                y += IsClosing(i, paragraphs.Count) ? ClosingDistance * lineHeight : distance;
            }

            DrawLines(paragraphs[i], bodyFont);
        }

        y += NameDistance * lineHeight;
        page.DrawText(name, bodyFont, settings.TextSize, textColor, left, y);
        if (files.Signature is { } signature)
        {
            var (pixelWidth, pixelHeight) = PngSize(signature);
            var height = settings.SignatureHeight * PointsPerMillimetre;
            var x = left + bodyFont.Measure(name, settings.TextSize) + SignatureGap;

            // the signature sits on the line of the name, a quarter of it below
            page.DrawPng(signature, x, y - (0.75 * height), height * pixelWidth / pixelHeight, height);
        }

        return page.Save(new PdfMetadata(title, name, subject));

        void DrawLines(List<string> lines, IPdfFont font)
        {
            for (var i = 0; i < lines.Count; i++)
            {
                y += i == 0 ? 0 : lineHeight;
                page.DrawText(lines[i], font, settings.TextSize, textColor, left, y);
            }
        }
    }

    /// <summary>
    /// Splits the text at blank lines into blocks of lines. The name at the end is left out, because it is always
    /// written separately.
    /// </summary>
    internal static List<List<string>> Blocks(string text, string name)
    {
        var blocks = new List<List<string>>();
        var current = new List<string>();
        foreach (var raw in text.ReplaceLineEndings("\n").Split('\n'))
        {
            var line = SingleLine(raw);
            if (line.Length > 0)
            {
                current.Add(line);
            }
            else if (current.Count > 0)
            {
                blocks.Add(current);
                current = [];
            }
        }

        if (current.Count > 0)
        {
            blocks.Add(current);
        }

        if (blocks.Count > 0 && string.Equals(blocks[^1][^1], SingleLine(name), StringComparison.OrdinalIgnoreCase))
        {
            blocks[^1].RemoveAt(blocks[^1].Count - 1);
            if (blocks[^1].Count == 0)
            {
                blocks.RemoveAt(blocks.Count - 1);
            }
        }

        return blocks;
    }

    /// <summary>Breaks a line at spaces so that each part fits; a word longer than the line is cut.</summary>
    internal static List<string> Wrap(string text, IPdfFont font, double size, double width)
    {
        var lines = new List<string>();
        var line = string.Empty;
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = line.Length == 0 ? word : $"{line} {word}";
            if (font.Measure(candidate, size) <= width)
            {
                line = candidate;
                continue;
            }

            if (line.Length > 0)
            {
                lines.Add(line);
            }

            line = word;
            while (line.Length > 1 && font.Measure(line, size) > width)
            {
                var length = line.Length - 1;
                while (length > 1 && font.Measure(line[..length], size) > width)
                {
                    length--;
                }

                lines.Add(line[..length]);
                line = line[length..];
            }
        }

        if (line.Length > 0)
        {
            lines.Add(line);
        }

        return lines;
    }

    /// <summary>The last block is the closing formula, unless there is only one.</summary>
    private static bool IsClosing(int index, int count) => index > 0 && index == count - 1;

    /// <summary>
    /// The distance between paragraphs: as set, or smaller if needed to fit into <paramref name="available"/> points
    /// between the first line and the name.
    /// </summary>
    private static double ParagraphDistance(double available, List<List<string>> paragraphs, CoverLetterLayoutSettings settings)
    {
        var lineHeight = settings.LineHeight;
        var gaps = Math.Max(0, paragraphs.Count - 2);
        var needed = (paragraphs.Sum(p => p.Count - 1) * lineHeight)
            + (paragraphs.Count > 1 ? ClosingDistance * lineHeight : 0)
            + (NameDistance * lineHeight);
        var smallest = Math.Min(settings.ParagraphSpacing, MinParagraphDistance * lineHeight);
        var excess = needed + (gaps * smallest) - available;
        if (excess > 0.01)
        {
            var lines = (int)Math.Ceiling(excess / lineHeight);
            throw new UnprocessableException(
                PdfErrorCodes.TextTooLong, $"The text does not fit on one page; it is about {lines} line(s) too long.")
            {
                Details = new Dictionary<string, object> { ["lines"] = lines },
            };
        }

        return gaps == 0 ? settings.ParagraphSpacing : Math.Min(settings.ParagraphSpacing, (available - needed) / gaps);
    }

    private static double TitleSize(IPdfFont font, string title, double size, double width)
    {
        var scale = Math.Min(1, width / Math.Max(1, font.Measure(title, size)));
        return scale >= MinTitleScale
            ? size * scale
            : throw new UnprocessableException(PdfErrorCodes.TitleTooLong, "The title does not fit on one line.");
    }

    private static void CheckCharacters(IPdfFont font, string text)
    {
        var missing = font.MissingCharacters(text);
        if (missing.Count > 0)
        {
            var characters = string.Join(' ', missing);
            throw new UnprocessableException(PdfErrorCodes.MissingCharacters, $"Not in the font: {characters}")
            {
                Details = new Dictionary<string, object> { ["characters"] = characters },
            };
        }
    }

    private static string SingleLine(string text) =>
        string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>Width and height from the PNG header.</summary>
    private static (int Width, int Height) PngSize(byte[] png)
    {
        if (png.Length < 24)
        {
            throw new UnprocessableException(Documents.DocumentFileTypes.InvalidFileCode, "The signature is not a PNG file.");
        }

        var width = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16));
        var height = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20));
        return width > 0 && height > 0
            ? (width, height)
            : throw new UnprocessableException(Documents.DocumentFileTypes.InvalidFileCode, "The signature is not a PNG file.");
    }
}
