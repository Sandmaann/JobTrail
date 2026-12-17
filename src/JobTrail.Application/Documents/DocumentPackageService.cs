using System.Globalization;
using JobTrail.Application.Common;
using JobTrail.Application.CoverLetters;
using JobTrail.Application.Pdf;
using JobTrail.Application.Persistence;
using JobTrail.Domain.Applications;
using JobTrail.Domain.Common;
using JobTrail.Domain.Documents;
using Microsoft.EntityFrameworkCore;

namespace JobTrail.Application.Documents;

public sealed record PackageFileDto(
    Guid Id,
    PackageFileKind Kind,
    string? DocumentName,
    int? DocumentVersion,
    string FileName,
    string ContentType,
    long Size,
    DateTimeOffset AddedAt);

/// <summary>A package with its files in order. <paramref name="FolderPath"/> is relative to the documents folder.</summary>
public sealed record DocumentPackageDto(
    Guid Id, Guid ApplicationId, string FolderPath, DateTimeOffset CreatedAt, DateTimeOffset? SentAt, IReadOnlyList<PackageFileDto> Files);

/// <summary>What goes into a new package.</summary>
/// <param name="DocumentVersionIds">Versions of master documents, in the order of the combined PDF.</param>
/// <param name="CoverLetter">Title, subject and date of the cover letter PDF; null leaves the letter out.</param>
/// <param name="Combine">Also make one PDF of the cover letter and the PDFs among the documents.</param>
/// <param name="AddHistoryEntry">Record the package in the history of the application.</param>
/// <param name="CoverLetterFileName">Name of the cover letter file, without extension; empty for the default.</param>
/// <param name="CombinedFileName">Name of the combined file, without extension; empty for the default.</param>
public sealed record CreatePackageInput(
    IReadOnlyList<Guid> DocumentVersionIds,
    CoverLetterPdfInput? CoverLetter = null,
    bool Combine = false,
    bool AddHistoryEntry = false,
    string? CoverLetterFileName = null,
    string? CombinedFileName = null);

/// <summary>The new package, and the files that are not in the combined PDF because they are no PDFs.</summary>
public sealed record CreatePackageResponse(DocumentPackageDto Package, IReadOnlyList<string> NotCombined);

public sealed record MarkPackageSentInput(bool Sent, bool AddHistoryEntry = false);

/// <summary>Opened files of a package for a ZIP; the caller disposes the contents.</summary>
public sealed record PackageArchive(string Name, IReadOnlyList<DocumentContent> Files);

/// <summary>Document packages of applications: copies of the documents in a folder per application.</summary>
public interface IDocumentPackageService
{
    /// <summary>The packages of an application, newest first.</summary>
    Task<IReadOnlyList<DocumentPackageDto>> ListAsync(Guid applicationId, CancellationToken cancellationToken);

    Task<CreatePackageResponse> CreateAsync(Guid applicationId, CreatePackageInput input, CancellationToken cancellationToken);

    /// <summary>Adds an own file to the folder of a package.</summary>
    Task<DocumentPackageDto> AddFileAsync(Guid id, DocumentUpload upload, CancellationToken cancellationToken);

    Task<DocumentPackageDto> MarkSentAsync(Guid id, MarkPackageSentInput input, CancellationToken cancellationToken);

    Task<DocumentContent> OpenFileAsync(Guid id, Guid fileId, CancellationToken cancellationToken);

    Task<PackageArchive> OpenAllAsync(Guid id, CancellationToken cancellationToken);
}

internal sealed class DocumentPackageService(
    IJobTrailDbContext db, IDocumentStorage storage, ICoverLetterPdfService coverLetters, IPdfMerger merger, TimeProvider time)
    : IDocumentPackageService
{
    private const string Pdf = "application/pdf";

    public async Task<IReadOnlyList<DocumentPackageDto>> ListAsync(Guid applicationId, CancellationToken cancellationToken)
    {
        await FindApplicationAsync(applicationId, cancellationToken);
        var packages = await db.DocumentPackages.Where(p => p.ApplicationId == applicationId)
            .OrderByDescending(p => p.CreatedAt).ToListAsync(cancellationToken);
        return [.. packages.Select(ToDto)];
    }

    public async Task<CreatePackageResponse> CreateAsync(Guid applicationId, CreatePackageInput input, CancellationToken cancellationToken)
    {
        var application = await FindApplicationAsync(applicationId, cancellationToken);
        if (input.DocumentVersionIds.Count == 0 && input.CoverLetter is null)
        {
            throw new DomainException(DomainErrorCodes.Required, "A package needs a cover letter or a document.");
        }

        // everything that can fail is done before the folder is created
        var company = await db.Companies.IncludeArchived()
            .Where(c => c.Id == application.CompanyId).Select(c => c.Name).FirstAsync(cancellationToken);
        var content = new List<NewFile>();
        if (input.CoverLetter is { } letter)
        {
            var name = FileName(input.CoverLetterFileName, $"Anschreiben_{company}");
            content.Add(new NewFile(
                new PackageFileSource(PackageFileKind.CoverLetter), name, Pdf,
                await coverLetters.RenderAsync(applicationId, letter, cancellationToken)));
        }

        foreach (var versionId in input.DocumentVersionIds.Distinct())
        {
            content.Add(await ReadVersionAsync(versionId, cancellationToken));
        }

        var notCombined = new List<string>();
        if (input.Combine)
        {
            notCombined.AddRange(content.Where(f => f.ContentType != Pdf).Select(f => f.FileName));
            var parts = content.Where(f => f.ContentType == Pdf).Select(f => new PdfPart(f.FileName, f.Content)).ToList();
            if (parts.Count == 0)
            {
                throw new DomainException(DomainErrorCodes.Required, "The combined file needs at least one PDF.");
            }

            var name = FileName(input.CombinedFileName, $"Bewerbung_{company}");
            var sender = await db.CoverLetterLayouts.FirstOrDefaultAsync(cancellationToken);
            var metadata = new PdfMetadata(Path.GetFileNameWithoutExtension(name), sender?.Settings.SenderName ?? string.Empty, string.Empty);
            content.Add(new NewFile(new PackageFileSource(PackageFileKind.Combined), name, Pdf, merger.Merge(parts, metadata)));
        }

        var position = application.JobPostingId is { } postingId
            ? await db.JobPostings.IncludeArchived().Where(p => p.Id == postingId).Select(p => p.Title).FirstOrDefaultAsync(cancellationToken)
            : null;
        var now = time.GetUtcNow();
        var date = Today().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var folder = storage.CreateFolder(
            $"{DocumentFolders.Applications}/{FileNames.Sanitize(company, "Firma")}",
            $"{FileNames.Sanitize(position, "Initiativbewerbung")}_{date}");
        var package = new DocumentPackage(applicationId, folder, now);
        try
        {
            foreach (var file in content)
            {
                using var stream = new MemoryStream(file.Content, writable: false);
                await SaveFileAsync(package, file.Source, file.FileName, file.ContentType, stream, now, cancellationToken);
            }

            db.DocumentPackages.Add(package);
            if (input.AddHistoryEntry)
            {
                AddHistoryEntry(application, package, HistoryEntryType.Note, HistoryDirection.Internal, "Unterlagen erstellt");
            }

            await db.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            foreach (var file in package.Files)
            {
                storage.Delete(file.StoredPath);
            }

            storage.DeleteEmptyFolder(folder);
            throw;
        }

        return new CreatePackageResponse(ToDto(package), notCombined);
    }

    public async Task<DocumentPackageDto> AddFileAsync(Guid id, DocumentUpload upload, CancellationToken cancellationToken)
    {
        var package = await FindAsync(id, cancellationToken);
        var content = upload.Content;
        if (!content.CanSeek)
        {
            throw new InvalidOperationException("Uploads must be seekable.");
        }

        var header = new byte[DocumentFileTypes.SignatureLength];
        var read = await content.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, cancellationToken);
        var contentType = DocumentFileTypes.Check(upload.FileName, upload.Length, header.AsSpan(0, read));
        content.Position = 0;

        var original = Path.GetFileName(upload.FileName.Replace('\\', '/'));
        var name = FileNames.Sanitize(Path.GetFileNameWithoutExtension(original)) + Path.GetExtension(original).ToLowerInvariant();
        var file = await SaveFileAsync(
            package, new PackageFileSource(PackageFileKind.Upload), name, contentType, content, time.GetUtcNow(), cancellationToken);
        db.PackageFiles.Add(file);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            storage.Delete(file.StoredPath);
            throw;
        }

        return ToDto(package);
    }

    public async Task<DocumentPackageDto> MarkSentAsync(Guid id, MarkPackageSentInput input, CancellationToken cancellationToken)
    {
        var package = await FindAsync(id, cancellationToken);
        var wasSent = package.SentAt is not null;
        package.MarkSent(input.Sent, time.GetUtcNow());
        if (input is { Sent: true, AddHistoryEntry: true } && !wasSent)
        {
            var application = await FindApplicationAsync(package.ApplicationId, cancellationToken);
            AddHistoryEntry(application, package, HistoryEntryType.Application, HistoryDirection.Outgoing, "Unterlagen gesendet");
        }

        await db.SaveChangesAsync(cancellationToken);
        return ToDto(package);
    }

    public async Task<DocumentContent> OpenFileAsync(Guid id, Guid fileId, CancellationToken cancellationToken)
    {
        var package = await FindAsync(id, cancellationToken);
        return Open(package.Files.FirstOrDefault(f => f.Id == fileId) ?? throw new NotFoundException("File"));
    }

    public async Task<PackageArchive> OpenAllAsync(Guid id, CancellationToken cancellationToken)
    {
        var package = await FindAsync(id, cancellationToken);
        var files = new List<DocumentContent>();
        try
        {
            // all are opened first, so a missing file is an error and not a broken ZIP
            foreach (var file in package.Files.OrderBy(f => f.Position))
            {
                files.Add(Open(file));
            }
        }
        catch
        {
            files.ForEach(f => f.Content.Dispose());
            throw;
        }

        var parts = package.FolderPath.Split('/');
        return new PackageArchive($"{parts[^2]}_{parts[^1]}.zip", files);
    }

    private DocumentContent Open(PackageFile file)
    {
        try
        {
            return new DocumentContent(file.FileName, file.ContentType, storage.OpenRead(file.StoredPath));
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new NotFoundException("File");
        }
    }

    private async Task<NewFile> ReadVersionAsync(Guid versionId, CancellationToken cancellationToken)
    {
        var version = await db.MasterDocumentVersions.FirstOrDefaultAsync(v => v.Id == versionId, cancellationToken)
            ?? throw new DomainException(DomainErrorCodes.InvalidReference, "A selected document does not exist any more.");
        var documentName = await db.MasterDocuments.Where(d => d.Id == version.MasterDocumentId).Select(d => d.Name).FirstAsync(cancellationToken);
        try
        {
            await using var stream = storage.OpenRead(version.StoredPath);
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer, cancellationToken);
            var source = new PackageFileSource(PackageFileKind.MasterDocument, documentName, version.Number);
            return new NewFile(source, version.FileName, version.ContentType, buffer.ToArray());
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new NotFoundException($"File of {documentName}");
        }
    }

    private async Task<PackageFile> SaveFileAsync(
        DocumentPackage package,
        PackageFileSource source,
        string fileName,
        string contentType,
        Stream content,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var saved = await storage.SaveAsync(package.FolderPath, fileName, content, cancellationToken);

        // the storage may have added a counter to the name
        var name = saved.StoredPath[(saved.StoredPath.LastIndexOf('/') + 1)..];
        return package.AddFile(source, new StoredDocumentFile(name, saved.StoredPath, contentType, saved.Size, saved.Sha256), now);
    }

    private void AddHistoryEntry(
        JobApplication application, DocumentPackage package, HistoryEntryType type, HistoryDirection direction, string title) =>
        application.AddHistoryEntry(new HistoryEntryData(
            Today(), type, direction, Content: $"{title}: {string.Join(", ", package.Files.OrderBy(f => f.Position).Select(f => f.FileName))}"));

    private DateOnly Today() => DateOnly.FromDateTime(time.GetLocalNow().DateTime);

    private static string FileName(string? wanted, string fallback) =>
        FileNames.Sanitize(string.IsNullOrWhiteSpace(wanted) ? fallback : wanted) + ".pdf";

    private async Task<JobApplication> FindApplicationAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Applications.IncludeArchived().FirstOrDefaultAsync(a => a.Id == id, cancellationToken)
        ?? throw new NotFoundException("Application");

    private async Task<DocumentPackage> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await db.DocumentPackages.FirstOrDefaultAsync(p => p.Id == id, cancellationToken) ?? throw new NotFoundException("Package");

    private static DocumentPackageDto ToDto(DocumentPackage p) => new(
        p.Id,
        p.ApplicationId,
        p.FolderPath,
        p.CreatedAt,
        p.SentAt,
        [.. p.Files.OrderBy(f => f.Position).Select(f => new PackageFileDto(
            f.Id, f.Kind, f.DocumentName, f.DocumentVersion, f.FileName, f.ContentType, f.Size, f.AddedAt))]);

    private sealed record NewFile(PackageFileSource Source, string FileName, string ContentType, byte[] Content);
}
