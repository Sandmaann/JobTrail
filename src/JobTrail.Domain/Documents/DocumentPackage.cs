using JobTrail.Domain.Common;

namespace JobTrail.Domain.Documents;

/// <summary>Where a file of a package comes from.</summary>
public enum PackageFileKind
{
    MasterDocument,
    CoverLetter,

    /// <summary>Cover letter and documents in one PDF.</summary>
    Combined,
    Upload,
}

/// <summary>
/// Origin of a package file. Name and version of the master document are kept as text, so they are still known after the
/// document was deleted.
/// </summary>
public sealed record PackageFileSource(PackageFileKind Kind, string? DocumentName = null, int? DocumentVersion = null);

/// <summary>
/// The documents put together for an application, in a folder of their own. The files are copies: the folder shows what
/// was sent, whatever happens to the master documents later.
/// </summary>
public sealed class DocumentPackage : Entity
{
    private readonly List<PackageFile> _files = [];

    public DocumentPackage(Guid applicationId, string folderPath, DateTimeOffset createdAt)
    {
        ApplicationId = applicationId;
        FolderPath = Guard.Required(folderPath, "Folder");
        CreatedAt = createdAt;
    }

    private DocumentPackage()
    {
        FolderPath = null!;
    }

    public Guid ApplicationId { get; private set; }

    /// <summary>Path relative to the documents folder, with forward slashes.</summary>
    public string FolderPath { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>When the package was marked as sent.</summary>
    public DateTimeOffset? SentAt { get; private set; }

    public IReadOnlyList<PackageFile> Files => _files;

    public PackageFile AddFile(PackageFileSource source, StoredDocumentFile file, DateTimeOffset now)
    {
        if (!Enum.IsDefined(source.Kind))
        {
            throw new DomainException(DomainErrorCodes.InvalidValue, "Unknown file kind.");
        }

        var added = new PackageFile(Id, _files.Count == 0 ? 1 : _files.Max(f => f.Position) + 1, source, file, now);
        _files.Add(added);
        return added;
    }

    /// <summary>Marks the package as sent or takes the mark back. The first date is kept when it is marked again.</summary>
    public void MarkSent(bool sent, DateTimeOffset now) => SentAt = sent ? SentAt ?? now : null;
}

/// <summary>One file in the folder of a package.</summary>
public sealed class PackageFile : Entity
{
    internal PackageFile(Guid packageId, int position, PackageFileSource source, StoredDocumentFile file, DateTimeOffset addedAt)
    {
        DocumentPackageId = packageId;
        Position = position;
        Kind = source.Kind;
        DocumentName = source.DocumentName;
        DocumentVersion = source.DocumentVersion;
        FileName = Guard.Required(file.FileName, "File name");
        StoredPath = Guard.Required(file.StoredPath, "Stored path");
        ContentType = Guard.Required(file.ContentType, "Content type");
        Size = file.Size;
        Sha256 = Guard.Required(file.Sha256, "Checksum");
        AddedAt = addedAt;
    }

    private PackageFile()
    {
        FileName = null!;
        StoredPath = null!;
        ContentType = null!;
        Sha256 = null!;
    }

    public Guid DocumentPackageId { get; private set; }

    /// <summary>Order in the package, from 1.</summary>
    public int Position { get; private set; }

    public PackageFileKind Kind { get; private set; }

    /// <summary>Name of the master document the file was copied from.</summary>
    public string? DocumentName { get; private set; }

    /// <summary>Version of the master document the file was copied from.</summary>
    public int? DocumentVersion { get; private set; }

    /// <summary>The name in the folder.</summary>
    public string FileName { get; private set; }

    /// <summary>Path relative to the documents folder, with forward slashes.</summary>
    public string StoredPath { get; private set; }

    public string ContentType { get; private set; }

    public long Size { get; private set; }

    /// <summary>SHA-256 of the content, lower-case hex.</summary>
    public string Sha256 { get; private set; }

    public DateTimeOffset AddedAt { get; private set; }
}
