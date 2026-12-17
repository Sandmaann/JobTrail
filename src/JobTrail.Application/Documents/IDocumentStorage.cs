namespace JobTrail.Application.Documents;

/// <summary>A file written to the documents folder.</summary>
public sealed record SavedFile(string StoredPath, long Size, string Sha256);

/// <summary>
/// The documents folder the user chose (master documents and application folders). Paths are relative to it, use
/// forward slashes and never leave it. Existing files are never overwritten.
/// </summary>
public interface IDocumentStorage
{
    /// <summary>
    /// Writes <paramref name="content"/> to <paramref name="folder"/> under <paramref name="fileName"/> (both already
    /// sanitized); when the name is taken, a counter is added (<c>Name (2).pdf</c>).
    /// </summary>
    Task<SavedFile> SaveAsync(string folder, string fileName, Stream content, CancellationToken cancellationToken);

    /// <summary>
    /// Creates a new folder in <paramref name="parent"/> and returns its path; when the name is taken, a counter is added
    /// (<c>Name (2)</c>). Both names are already sanitized.
    /// </summary>
    string CreateFolder(string parent, string name);

    /// <summary>Deletes a folder if nothing is in it.</summary>
    void DeleteEmptyFolder(string folder);

    /// <summary>Opens a stored file for reading; <see cref="FileNotFoundException"/> when it is gone.</summary>
    Stream OpenRead(string storedPath);

    /// <summary>Deletes a stored file; a missing file is not an error.</summary>
    void Delete(string storedPath);
}

/// <summary>Names of the subfolders in the documents folder. The user sees them on the NAS, so they are German.</summary>
public static class DocumentFolders
{
    public const string MasterDocuments = "Stammdokumente";
    public const string Applications = "Bewerbungen";
    public const string CoverLetterLayout = "Anschreiben-Layout";
}
