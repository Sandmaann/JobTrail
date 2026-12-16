namespace JobTrail.Infrastructure.Storage;

/// <summary>Where master documents and application folders are kept.</summary>
public sealed class DocumentsOptions
{
    public const string SectionName = "Documents";

    /// <summary>
    /// The documents folder, e.g. a shared folder on the NAS mounted into the container. Relative paths are resolved
    /// against the content root; empty means the folder <c>documents</c> inside the data directory.
    /// </summary>
    public string? RootPath { get; set; }
}
