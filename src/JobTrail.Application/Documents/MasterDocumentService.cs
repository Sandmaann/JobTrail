using JobTrail.Application.Common;
using JobTrail.Application.Persistence;
using JobTrail.Domain.Documents;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace JobTrail.Application.Documents;

public sealed record MasterDocumentVersionDto(Guid Id, int Number, string FileName, string ContentType, long Size, DateTimeOffset UploadedAt);

/// <summary>A master document with its versions, newest first.</summary>
public sealed record MasterDocumentDto(
    Guid Id,
    string Name,
    MasterDocumentKind Kind,
    bool SelectedByDefault,
    DateTimeOffset CreatedAt,
    IReadOnlyList<MasterDocumentVersionDto> Versions);

public sealed record MasterDocumentInput(string Name, MasterDocumentKind Kind, bool SelectedByDefault);

/// <summary>An uploaded file: its name as given by the browser, its length and its content.</summary>
public sealed record DocumentUpload(string FileName, long Length, Stream Content);

/// <summary>An opened version file; the caller disposes <see cref="Content"/>.</summary>
public sealed record DocumentContent(string FileName, string ContentType, Stream Content);

public interface IMasterDocumentService
{
    Task<IReadOnlyList<MasterDocumentDto>> ListAsync(CancellationToken cancellationToken);

    Task<MasterDocumentDto> CreateAsync(MasterDocumentInput input, DocumentUpload upload, CancellationToken cancellationToken);

    Task<MasterDocumentDto> AddVersionAsync(Guid id, DocumentUpload upload, CancellationToken cancellationToken);

    Task<MasterDocumentDto> UpdateAsync(Guid id, MasterDocumentInput input, CancellationToken cancellationToken);

    /// <summary>Deletes the document and the files of all its versions. Packages keep their own copies.</summary>
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);

    Task<DocumentContent> OpenVersionAsync(Guid id, Guid versionId, CancellationToken cancellationToken);
}

internal sealed partial class MasterDocumentService(
    IJobTrailDbContext db, IDocumentStorage storage, TimeProvider time, ILogger<MasterDocumentService> logger) : IMasterDocumentService
{
    private const string Entity = "Master document";

    public async Task<IReadOnlyList<MasterDocumentDto>> ListAsync(CancellationToken cancellationToken)
    {
        var documents = await db.MasterDocuments.ToListAsync(cancellationToken);
        return [.. documents.OrderBy(d => d.Kind).ThenBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase).Select(ToDto)];
    }

    public async Task<MasterDocumentDto> CreateAsync(MasterDocumentInput input, DocumentUpload upload, CancellationToken cancellationToken)
    {
        // name and kind are checked before anything is written
        var details = MasterDocument.Check(new MasterDocumentDetails(input.Name, input.Kind, input.SelectedByDefault));
        var file = await StoreAsync(details.Name, 1, upload, cancellationToken);
        var document = new MasterDocument(details, file, time.GetUtcNow());
        db.MasterDocuments.Add(document);
        await SaveOrRemoveFileAsync(file, cancellationToken);
        return ToDto(document);
    }

    public async Task<MasterDocumentDto> AddVersionAsync(Guid id, DocumentUpload upload, CancellationToken cancellationToken)
    {
        var document = await FindAsync(id, cancellationToken);
        var file = await StoreAsync(document.Name, document.CurrentVersion.Number + 1, upload, cancellationToken);
        var version = document.AddVersion(file, time.GetUtcNow());
        db.MasterDocumentVersions.Add(version);
        await SaveOrRemoveFileAsync(file, cancellationToken);
        return ToDto(document);
    }

    public async Task<MasterDocumentDto> UpdateAsync(Guid id, MasterDocumentInput input, CancellationToken cancellationToken)
    {
        var document = await FindAsync(id, cancellationToken);
        document.Update(new MasterDocumentDetails(input.Name, input.Kind, input.SelectedByDefault));
        await db.SaveChangesAsync(cancellationToken);
        return ToDto(document);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var document = await FindAsync(id, cancellationToken);
        var paths = document.Versions.Select(v => v.StoredPath).ToList();
        db.MasterDocuments.Remove(document);
        await db.SaveChangesAsync(cancellationToken);
        foreach (var path in paths)
        {
            try
            {
                storage.Delete(path);
            }
            catch (IOException e)
            {
                // the record is gone; a file left behind does no harm
                LogDeleteFailed(e);
            }
        }
    }

    public async Task<DocumentContent> OpenVersionAsync(Guid id, Guid versionId, CancellationToken cancellationToken)
    {
        var document = await FindAsync(id, cancellationToken);
        var version = document.Versions.FirstOrDefault(v => v.Id == versionId) ?? throw new NotFoundException("Version");
        try
        {
            return new DocumentContent(version.FileName, version.ContentType, storage.OpenRead(version.StoredPath));
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new NotFoundException("File");
        }
    }

    private async Task<StoredDocumentFile> StoreAsync(string documentName, int number, DocumentUpload upload, CancellationToken cancellationToken)
    {
        var content = upload.Content;
        if (!content.CanSeek)
        {
            throw new InvalidOperationException("Uploads must be seekable.");
        }

        var header = new byte[DocumentFileTypes.SignatureLength];
        var read = await content.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, cancellationToken);
        var contentType = DocumentFileTypes.Check(upload.FileName, upload.Length, header.AsSpan(0, read));
        content.Position = 0;

        var name = FileNames.Sanitize(documentName);
        var extension = Path.GetExtension(upload.FileName).ToLowerInvariant();
        var folder = $"{DocumentFolders.MasterDocuments}/{name}";
        var saved = await storage.SaveAsync(folder, $"{name}_v{number}{extension}", content, cancellationToken);
        if (saved.Size > DocumentFileTypes.MaxSize)
        {
            storage.Delete(saved.StoredPath);
            DocumentFileTypes.Check(upload.FileName, saved.Size, header);
        }

        var originalName = Path.GetFileName(upload.FileName.Replace('\\', '/'));
        return new StoredDocumentFile(FileNames.Sanitize(originalName, $"{name}{extension}", 200), saved.StoredPath, contentType, saved.Size, saved.Sha256);
    }

    private async Task SaveOrRemoveFileAsync(StoredDocumentFile file, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            storage.Delete(file.StoredPath);
            throw;
        }
    }

    private async Task<MasterDocument> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await db.MasterDocuments.FirstOrDefaultAsync(d => d.Id == id, cancellationToken) ?? throw new NotFoundException(Entity);

    private static MasterDocumentDto ToDto(MasterDocument d) => new(
        d.Id,
        d.Name,
        d.Kind,
        d.SelectedByDefault,
        d.CreatedAt,
        [.. d.Versions.OrderByDescending(v => v.Number)
            .Select(v => new MasterDocumentVersionDto(v.Id, v.Number, v.FileName, v.ContentType, v.Size, v.UploadedAt))]);

    [LoggerMessage(Level = LogLevel.Warning, Message = "A file of a deleted master document could not be deleted")]
    private partial void LogDeleteFailed(Exception exception);
}
