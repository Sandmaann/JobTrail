using JobTrail.Domain.Common;

namespace JobTrail.Domain.Documents;

public enum MasterDocumentKind
{
    Cv,
    CoverLetterTemplate,
    Reference,
    Certificate,
    Profile,
    Other,
}

/// <summary>Name, kind and default selection of a master document.</summary>
public sealed record MasterDocumentDetails(string Name, MasterDocumentKind Kind, bool SelectedByDefault);

/// <summary>A stored file of one version: where it lies in the documents folder and what it contains.</summary>
public sealed record StoredDocumentFile(string FileName, string StoredPath, string ContentType, long Size, string Sha256);

/// <summary>
/// A document used for applications (CV, reference, certificate …). Uploading a new version never replaces an old one,
/// so a package always knows which version it took.
/// </summary>
public sealed class MasterDocument : Entity
{
    public const int MaxNameLength = 200;

    private readonly List<MasterDocumentVersion> _versions = [];

    public MasterDocument(MasterDocumentDetails details, StoredDocumentFile file, DateTimeOffset now)
    {
        Name = null!;
        Update(details);
        CreatedAt = now;
        AddVersion(file, now);
    }

    private MasterDocument()
    {
        Name = null!;
    }

    public string Name { get; private set; }

    public MasterDocumentKind Kind { get; private set; }

    /// <summary>Preselected when a document package is put together.</summary>
    public bool SelectedByDefault { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public IReadOnlyList<MasterDocumentVersion> Versions => _versions;

    /// <summary>The newest version.</summary>
    public MasterDocumentVersion CurrentVersion => _versions.MaxBy(v => v.Number)!;

    public void Update(MasterDocumentDetails details)
    {
        var checkedDetails = Check(details);
        Name = checkedDetails.Name;
        Kind = checkedDetails.Kind;
        SelectedByDefault = checkedDetails.SelectedByDefault;
    }

    /// <summary>Validates the details and returns them with the name trimmed, without changing anything.</summary>
    public static MasterDocumentDetails Check(MasterDocumentDetails details)
    {
        var name = Guard.Required(details.Name, "Name");
        if (name.Length > MaxNameLength)
        {
            throw new DomainException(DomainErrorCodes.OutOfRange, $"Name must be at most {MaxNameLength} characters.");
        }

        if (!Enum.IsDefined(details.Kind))
        {
            throw new DomainException(DomainErrorCodes.InvalidValue, "Unknown document kind.");
        }

        return details with { Name = name };
    }

    public MasterDocumentVersion AddVersion(StoredDocumentFile file, DateTimeOffset now)
    {
        var number = _versions.Count == 0 ? 1 : _versions.Max(v => v.Number) + 1;
        var version = new MasterDocumentVersion(Id, number, file, now);
        _versions.Add(version);
        return version;
    }
}

/// <summary>One uploaded file of a master document.</summary>
public sealed class MasterDocumentVersion : Entity
{
    internal MasterDocumentVersion(Guid masterDocumentId, int number, StoredDocumentFile file, DateTimeOffset uploadedAt)
    {
        MasterDocumentId = masterDocumentId;
        Number = number;
        FileName = Guard.Required(file.FileName, "File name");
        StoredPath = Guard.Required(file.StoredPath, "Stored path");
        ContentType = Guard.Required(file.ContentType, "Content type");
        Size = file.Size;
        Sha256 = Guard.Required(file.Sha256, "Checksum");
        UploadedAt = uploadedAt;
    }

    private MasterDocumentVersion()
    {
        FileName = null!;
        StoredPath = null!;
        ContentType = null!;
        Sha256 = null!;
    }

    public Guid MasterDocumentId { get; private set; }

    /// <summary>1 for the first upload, counting up.</summary>
    public int Number { get; private set; }

    /// <summary>The file name as uploaded.</summary>
    public string FileName { get; private set; }

    /// <summary>Path relative to the documents folder, with forward slashes.</summary>
    public string StoredPath { get; private set; }

    public string ContentType { get; private set; }

    public long Size { get; private set; }

    /// <summary>SHA-256 of the content, lower-case hex.</summary>
    public string Sha256 { get; private set; }

    public DateTimeOffset UploadedAt { get; private set; }
}
