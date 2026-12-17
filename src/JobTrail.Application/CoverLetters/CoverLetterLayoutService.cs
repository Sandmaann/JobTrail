using JobTrail.Application.Common;
using JobTrail.Application.Documents;
using JobTrail.Application.Persistence;
using JobTrail.Domain.CoverLetters;
using JobTrail.Domain.Documents;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace JobTrail.Application.CoverLetters;

public sealed record CoverLetterLayoutFileDto(CoverLetterFileSlot Slot, string FileName, long Size, DateTimeOffset UploadedAt);

/// <summary>The layout of the cover letter PDF. A PDF can be made once <paramref name="IsComplete"/> is set.</summary>
public sealed record CoverLetterLayoutDto(
    CoverLetterLayoutSettings Settings, IReadOnlyList<CoverLetterLayoutFileDto> Files, bool IsComplete);

/// <summary>The one cover letter layout: positions, fonts, template and signature.</summary>
public interface ICoverLetterLayoutService
{
    Task<CoverLetterLayoutDto> GetAsync(CancellationToken cancellationToken);

    Task<CoverLetterLayoutDto> UpdateAsync(CoverLetterLayoutSettings settings, CancellationToken cancellationToken);

    /// <summary>Stores a file and replaces the one in the slot.</summary>
    /// <exception cref="UnprocessableException">The file has the wrong type.</exception>
    Task<CoverLetterLayoutDto> SetFileAsync(CoverLetterFileSlot slot, DocumentUpload upload, CancellationToken cancellationToken);

    Task<CoverLetterLayoutDto> RemoveFileAsync(CoverLetterFileSlot slot, CancellationToken cancellationToken);
}

internal sealed partial class CoverLetterLayoutService(
    IJobTrailDbContext db, IDocumentStorage storage, TimeProvider time, ILogger<CoverLetterLayoutService> logger) : ICoverLetterLayoutService
{
    public async Task<CoverLetterLayoutDto> GetAsync(CancellationToken cancellationToken) =>
        ToDto(await db.CoverLetterLayouts.FirstOrDefaultAsync(cancellationToken) ?? new CoverLetterLayout(new CoverLetterLayoutSettings()));

    public async Task<CoverLetterLayoutDto> UpdateAsync(CoverLetterLayoutSettings settings, CancellationToken cancellationToken)
    {
        var layout = await FindOrAddAsync(cancellationToken);
        layout.Update(settings);
        await db.SaveChangesAsync(cancellationToken);
        return ToDto(layout);
    }

    public async Task<CoverLetterLayoutDto> SetFileAsync(CoverLetterFileSlot slot, DocumentUpload upload, CancellationToken cancellationToken)
    {
        var content = upload.Content;
        if (!content.CanSeek)
        {
            throw new InvalidOperationException("Uploads must be seekable.");
        }

        var header = new byte[CoverLetterFileTypes.HeaderLength];
        var read = await content.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, cancellationToken);
        var contentType = CoverLetterFileTypes.Check(slot, upload.Length, header.AsSpan(0, read));
        content.Position = 0;

        var layout = await FindOrAddAsync(cancellationToken);
        var fileName = FileNames.Sanitize(Path.GetFileName(upload.FileName.Replace('\\', '/')), slot.ToString(), 200);
        var saved = await storage.SaveAsync(DocumentFolders.CoverLetterLayout, fileName, content, cancellationToken);
        CoverLetterLayoutFile? replaced;
        try
        {
            (var added, replaced) = layout.SetFile(
                slot, new StoredDocumentFile(fileName, saved.StoredPath, contentType, saved.Size, saved.Sha256), time.GetUtcNow());
            db.CoverLetterLayoutFiles.Add(added);
            await db.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            storage.Delete(saved.StoredPath);
            throw;
        }

        DeleteFile(replaced);
        return ToDto(layout);
    }

    public async Task<CoverLetterLayoutDto> RemoveFileAsync(CoverLetterFileSlot slot, CancellationToken cancellationToken)
    {
        var layout = await FindOrAddAsync(cancellationToken);
        var removed = layout.RemoveFile(slot) ?? throw new NotFoundException("File");
        await db.SaveChangesAsync(cancellationToken);
        DeleteFile(removed);
        return ToDto(layout);
    }

    private void DeleteFile(CoverLetterLayoutFile? file)
    {
        if (file is null)
        {
            return;
        }

        try
        {
            storage.Delete(file.StoredPath);
        }
        catch (IOException e)
        {
            // the record is gone; a file left behind does no harm
            LogDeleteFailed(e);
        }
    }

    private async Task<CoverLetterLayout> FindOrAddAsync(CancellationToken cancellationToken)
    {
        if (await db.CoverLetterLayouts.FirstOrDefaultAsync(cancellationToken) is { } existing)
        {
            return existing;
        }

        var layout = new CoverLetterLayout(new CoverLetterLayoutSettings());
        db.CoverLetterLayouts.Add(layout);
        return layout;
    }

    private static CoverLetterLayoutDto ToDto(CoverLetterLayout layout) => new(
        layout.Settings,
        [.. layout.Files.OrderBy(f => f.Slot).Select(f => new CoverLetterLayoutFileDto(f.Slot, f.FileName, f.Size, f.UploadedAt))],
        layout.IsComplete);

    [LoggerMessage(Level = LogLevel.Warning, Message = "A replaced file of the cover letter layout could not be deleted")]
    private partial void LogDeleteFailed(Exception exception);
}

/// <summary>Which file belongs into which slot, checked by its leading bytes.</summary>
internal static class CoverLetterFileTypes
{
    public const int HeaderLength = 8;

    /// <summary>The font has PostScript outlines (most OTF files), which cannot be embedded.</summary>
    public const string OtfFontCode = "font_otf_unsupported";

    public const string InvalidLayoutFileCode = "invalid_layout_file";

    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private static readonly byte[] TrueTypeSignature = [0, 1, 0, 0];

    /// <summary>Returns the content type, or throws <see cref="UnprocessableException"/>.</summary>
    public static string Check(CoverLetterFileSlot slot, long size, ReadOnlySpan<byte> header)
    {
        if (size > DocumentFileTypes.MaxSize)
        {
            throw Invalid($"The file must be at most {DocumentFileTypes.MaxSize / 1024 / 1024} MB.");
        }

        switch (slot)
        {
            case CoverLetterFileSlot.Template:
                return header.StartsWith("%PDF"u8) ? "application/pdf" : throw Invalid("The template must be a PDF.");
            case CoverLetterFileSlot.Signature:
                return header.StartsWith(PngSignature) ? "image/png" : throw Invalid("The signature must be a PNG image.");
            default:
                if (header.StartsWith("OTTO"u8))
                {
                    throw new UnprocessableException(
                        OtfFontCode, "OTF fonts with PostScript outlines are not supported; convert the font to TTF.");
                }

                return header.StartsWith(TrueTypeSignature) || header.StartsWith("true"u8)
                    ? "font/ttf"
                    : throw Invalid("The font must be a TTF file.");
        }
    }

    private static UnprocessableException Invalid(string message) => new(InvalidLayoutFileCode, message);
}
