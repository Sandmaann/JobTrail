using JobTrail.Domain.Common;

namespace JobTrail.Domain.Documents;

/// <summary>Settings of the documents folder kept in the database. There is one row per installation.</summary>
public sealed class DocumentSettings : Entity
{
    public const int MaxNetworkPathLength = 500;

    public DocumentSettings(string? networkPath) => Update(networkPath);

    private DocumentSettings()
    {
    }

    /// <summary>How the user's computer reaches the documents folder, e.g. <c>\\NAS\JobTrail-Dokumente</c>; only shown and copied.</summary>
    public string? NetworkPath { get; private set; }

    public void Update(string? networkPath)
    {
        // folder paths are appended, so a separator at the end is not needed
        var path = Guard.Optional(Guard.Optional(networkPath)?.TrimEnd('/', '\\'));
        NetworkPath = path is { Length: > MaxNetworkPathLength }
            ? throw new DomainException(DomainErrorCodes.OutOfRange, $"The network path must be at most {MaxNetworkPathLength} characters.")
            : path;
    }
}
