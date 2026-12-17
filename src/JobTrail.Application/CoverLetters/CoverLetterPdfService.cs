using System.Text.RegularExpressions;
using JobTrail.Application.Common;
using JobTrail.Application.Documents;
using JobTrail.Application.Pdf;
using JobTrail.Application.Persistence;
using JobTrail.Domain.CoverLetters;
using Microsoft.EntityFrameworkCore;

namespace JobTrail.Application.CoverLetters;

/// <summary>What to write above the letter; empty values are filled from company, posting and today's date.</summary>
public sealed record CoverLetterPdfInput(string? Title = null, string? Subject = null, DateOnly? Date = null);

/// <summary>Makes the cover letter PDF on the user's template. Nothing is stored.</summary>
public interface ICoverLetterPdfService
{
    /// <exception cref="NotFoundException">The application does not exist.</exception>
    /// <exception cref="ConflictException">The application has no letter, or the layout is incomplete.</exception>
    /// <exception cref="UnprocessableException">The text does not fit, or a file or font cannot be used.</exception>
    Task<byte[]> RenderAsync(Guid applicationId, CoverLetterPdfInput input, CancellationToken cancellationToken);

    /// <summary>A PDF with a sample letter, to check the layout.</summary>
    /// <exception cref="ConflictException">The layout is incomplete.</exception>
    /// <exception cref="UnprocessableException">The text does not fit, or a file or font cannot be used.</exception>
    Task<byte[]> RenderSampleAsync(CancellationToken cancellationToken);
}

internal sealed partial class CoverLetterPdfService(
    IJobTrailDbContext db, IDocumentStorage storage, IPdfTemplateEngine engine, TimeProvider time) : ICoverLetterPdfService
{
    // German because the letter is
    private const string SampleTitle = "Anschreiben Muster GmbH Entwicklung";
    private const string SampleSubject = "Bewerbung für die Softwareentwicklung";
    private const string SampleText = """
        Sehr geehrte Damen und Herren,

        dies ist ein Beispieltext, mit dem du Ränder, Schrift und Abstände prüfen kannst. Er ist so lang, dass er über mehrere Zeilen läuft und der Umbruch am rechten Rand zu sehen ist.

        Der zweite Absatz zeigt den Abstand zwischen zwei Absätzen. Umlaute und Sonderzeichen wie ä, ö, ü, ß, € und „Anführungszeichen“ sollten richtig aussehen.

        Viele Grüße
        """;

    public async Task<byte[]> RenderAsync(Guid applicationId, CoverLetterPdfInput input, CancellationToken cancellationToken)
    {
        var application = await db.Applications.IncludeArchived().FirstOrDefaultAsync(a => a.Id == applicationId, cancellationToken)
            ?? throw new NotFoundException("Application");
        if (application.CoverLetter is not { } text)
        {
            throw new ConflictException(ConflictCodes.CoverLetterMissing, "The application has no cover letter yet.");
        }

        var company = await db.Companies.IncludeArchived()
            .Where(c => c.Id == application.CompanyId).Select(c => c.Name).FirstAsync(cancellationToken);
        var position = application.JobPostingId is { } postingId
            ? await db.JobPostings.IncludeArchived().Where(p => p.Id == postingId).Select(p => p.Title).FirstOrDefaultAsync(cancellationToken)
            : null;
        position = position is null ? null : GenderSuffix().Replace(position, string.Empty).Trim();
        var content = new CoverLetterContent(
            Or(input.Title, $"Anschreiben {company} {position}"),
            Or(input.Subject, string.IsNullOrEmpty(position) ? "Initiativbewerbung" : $"Bewerbung als {position}"),
            input.Date ?? Today(),
            text);
        return await RenderAsync(content, cancellationToken);
    }

    public Task<byte[]> RenderSampleAsync(CancellationToken cancellationToken) =>
        RenderAsync(new CoverLetterContent(SampleTitle, SampleSubject, Today(), SampleText), cancellationToken);

    private async Task<byte[]> RenderAsync(CoverLetterContent content, CancellationToken cancellationToken)
    {
        var layout = await db.CoverLetterLayouts.FirstOrDefaultAsync(cancellationToken);
        if (layout is not { IsComplete: true })
        {
            throw Incomplete("Template, fonts or sender name are missing in the cover letter layout.");
        }

        var files = new CoverLetterLayoutContents(
            await ReadRequiredAsync(CoverLetterFileSlot.Template),
            await ReadRequiredAsync(CoverLetterFileSlot.TitleFont),
            await ReadRequiredAsync(CoverLetterFileSlot.BodyFont),
            await ReadRequiredAsync(CoverLetterFileSlot.BoldFont),
            await ReadAsync(CoverLetterFileSlot.Signature));
        return CoverLetterPdfLayouter.Render(engine, layout.Settings, files, content);

        async Task<byte[]> ReadRequiredAsync(CoverLetterFileSlot slot) =>
            await ReadAsync(slot) ?? throw Incomplete($"The file for {slot} is missing.");

        async Task<byte[]?> ReadAsync(CoverLetterFileSlot slot)
        {
            if (layout.File(slot) is not { } file)
            {
                return null;
            }

            try
            {
                await using var stream = storage.OpenRead(file.StoredPath);
                using var buffer = new MemoryStream();
                await stream.CopyToAsync(buffer, cancellationToken);
                return buffer.ToArray();
            }
            catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
            {
                throw Incomplete($"The file {file.FileName} is gone from the documents folder.");
            }
        }
    }

    private DateOnly Today() => DateOnly.FromDateTime(time.GetLocalNow().DateTime);

    private static ConflictException Incomplete(string message) => new(ConflictCodes.CoverLetterLayoutIncomplete, message);

    private static string Or(string? value, string fallback) => string.IsNullOrWhiteSpace(value) ? fallback : value;

    /// <summary>"(m/w/d)" and its variants, which belong into a posting but not into a letter.</summary>
    [GeneratedRegex(@"\s*\(\s*[a-z]\s*[/|]\s*[a-z]\s*([/|]\s*[a-z]\s*)?\)", RegexOptions.IgnoreCase)]
    private static partial Regex GenderSuffix();
}
