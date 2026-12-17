using System.Text.RegularExpressions;
using JobTrail.Domain.Common;
using JobTrail.Domain.Documents;

namespace JobTrail.Domain.CoverLetters;

/// <summary>The files a cover letter PDF is made from.</summary>
public enum CoverLetterFileSlot
{
    Template,
    TitleFont,
    BodyFont,
    BoldFont,
    Signature,
}

/// <summary>
/// Who signs, and where the text goes on the template. Positions are in millimetres from the edges of the page,
/// font sizes and line distances in points.
/// </summary>
public sealed record CoverLetterLayoutSettings
{
    public string? SenderName { get; init; }

    /// <summary>Written before the date, e.g. "Musterstadt".</summary>
    public string? Place { get; init; }

    /// <summary>Text in the template that stands for the title; it is removed before the real title is written.</summary>
    public string? PlaceholderTitle { get; init; }

    /// <summary>Colour as <c>#rrggbb</c>.</summary>
    public string TitleColor { get; init; } = "#1f4e79";

    /// <summary>Colour as <c>#rrggbb</c>.</summary>
    public string TextColor { get; init; } = "#222222";

    public double LeftMargin { get; init; } = 25;

    public double RightMargin { get; init; } = 20;

    /// <summary>Baseline of the title, from the top.</summary>
    public double TitlePosition { get; init; } = 20;

    /// <summary>Baseline of the date line, from the top; subject and text follow below.</summary>
    public double DatePosition { get; init; } = 75;

    /// <summary>Space kept free at the bottom.</summary>
    public double BottomMargin { get; init; } = 20;

    public double SignatureHeight { get; init; } = 15;

    public double TitleSize { get; init; } = 18;

    public double TextSize { get; init; } = 11;

    /// <summary>Distance between two lines of a paragraph.</summary>
    public double LineHeight { get; init; } = 16;

    /// <summary>Distance between the last line of a paragraph and the first of the next.</summary>
    public double ParagraphSpacing { get; init; } = 26;
}

/// <summary>Layout of the cover letter PDF: settings and uploaded files. There is one per installation.</summary>
public sealed partial class CoverLetterLayout : Entity
{
    public const int MaxTextLength = 200;

    private readonly List<CoverLetterLayoutFile> _files = [];

    public CoverLetterLayout(CoverLetterLayoutSettings settings)
    {
        Settings = null!;
        Update(settings);
    }

    private CoverLetterLayout()
    {
        Settings = null!;
    }

    public CoverLetterLayoutSettings Settings { get; private set; }

    public IReadOnlyList<CoverLetterLayoutFile> Files => _files;

    /// <summary>Everything needed to make a PDF is there; only the signature is optional.</summary>
    public bool IsComplete =>
        Settings.SenderName is not null
        && Enum.GetValues<CoverLetterFileSlot>().All(s => s == CoverLetterFileSlot.Signature || File(s) is not null);

    public CoverLetterLayoutFile? File(CoverLetterFileSlot slot) => _files.FirstOrDefault(f => f.Slot == slot);

    public void Update(CoverLetterLayoutSettings settings)
    {
        Settings = settings with
        {
            SenderName = Text(settings.SenderName, "Sender name"),
            Place = Text(settings.Place, "Place"),
            PlaceholderTitle = Text(settings.PlaceholderTitle, "Placeholder title"),
            TitleColor = Color(settings.TitleColor, "Title colour"),
            TextColor = Color(settings.TextColor, "Text colour"),
            LeftMargin = Range(settings.LeftMargin, 0, 150, "Left margin"),
            RightMargin = Range(settings.RightMargin, 0, 150, "Right margin"),
            TitlePosition = Range(settings.TitlePosition, 0, 400, "Title position"),
            DatePosition = Range(settings.DatePosition, 0, 400, "Date position"),
            BottomMargin = Range(settings.BottomMargin, 0, 400, "Bottom margin"),
            SignatureHeight = Range(settings.SignatureHeight, 3, 60, "Signature height"),
            TitleSize = Range(settings.TitleSize, 6, 48, "Title size"),
            TextSize = Range(settings.TextSize, 6, 24, "Text size"),
            LineHeight = Range(settings.LineHeight, 6, 48, "Line height"),
            ParagraphSpacing = Range(settings.ParagraphSpacing, 6, 96, "Paragraph spacing"),
        };
    }

    /// <summary>Puts a file into a slot and returns the new entry and the one it replaces, if any.</summary>
    public (CoverLetterLayoutFile Added, CoverLetterLayoutFile? Replaced) SetFile(
        CoverLetterFileSlot slot, StoredDocumentFile file, DateTimeOffset now)
    {
        if (!Enum.IsDefined(slot))
        {
            throw new DomainException(DomainErrorCodes.InvalidValue, "Unknown file slot.");
        }

        var replaced = RemoveFile(slot);
        var added = new CoverLetterLayoutFile(Id, slot, file, now);
        _files.Add(added);
        return (added, replaced);
    }

    /// <summary>Empties a slot and returns what was in it.</summary>
    public CoverLetterLayoutFile? RemoveFile(CoverLetterFileSlot slot)
    {
        var file = File(slot);
        if (file is not null)
        {
            _files.Remove(file);
        }

        return file;
    }

    private static string? Text(string? value, string field)
    {
        var text = Guard.Optional(value);
        return text is { Length: > MaxTextLength }
            ? throw new DomainException(DomainErrorCodes.OutOfRange, $"{field} must be at most {MaxTextLength} characters.")
            : text;
    }

    private static string Color(string? value, string field)
    {
        var color = Guard.Required(value, field);
        return ColorPattern().IsMatch(color)
            ? color.ToLowerInvariant()
            : throw new DomainException(DomainErrorCodes.InvalidValue, $"{field} must look like #1f4e79.");
    }

    private static double Range(double value, double min, double max, string field) =>
        value >= min && value <= max
            ? value
            : throw new DomainException(DomainErrorCodes.OutOfRange, $"{field} must be between {min} and {max}.");

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex ColorPattern();
}

/// <summary>An uploaded file of the cover letter layout.</summary>
public sealed class CoverLetterLayoutFile : Entity
{
    internal CoverLetterLayoutFile(Guid layoutId, CoverLetterFileSlot slot, StoredDocumentFile file, DateTimeOffset uploadedAt)
    {
        CoverLetterLayoutId = layoutId;
        Slot = slot;
        FileName = Guard.Required(file.FileName, "File name");
        StoredPath = Guard.Required(file.StoredPath, "Stored path");
        Size = file.Size;
        UploadedAt = uploadedAt;
    }

    private CoverLetterLayoutFile()
    {
        FileName = null!;
        StoredPath = null!;
    }

    public Guid CoverLetterLayoutId { get; private set; }

    public CoverLetterFileSlot Slot { get; private set; }

    /// <summary>The file name as uploaded.</summary>
    public string FileName { get; private set; }

    /// <summary>Path relative to the documents folder, with forward slashes.</summary>
    public string StoredPath { get; private set; }

    public long Size { get; private set; }

    public DateTimeOffset UploadedAt { get; private set; }
}
