namespace JobTrail.Application.Import;

/// <summary>Imports the spreadsheet tracker ("Bewerbungen" and "Verlauf" as CSV), with a preview first.</summary>
public interface ITrackerImportService
{
    /// <summary>Analyses the files and returns what would be created; writes nothing.</summary>
    Task<ImportPreview> PreviewAsync(ImportRequest request, CancellationToken cancellationToken);

    /// <summary>Imports everything the preview shows in one transaction.</summary>
    /// <exception cref="Common.ConflictException">When the preview still has file problems or open decisions.</exception>
    Task<ImportSummary> ImportAsync(ImportRequest request, CancellationToken cancellationToken);
}
