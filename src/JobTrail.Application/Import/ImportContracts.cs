using JobTrail.Domain.Applications;

namespace JobTrail.Application.Import;

/// <summary>
/// Both CSV exports of the spreadsheet tracker ("Bewerbungen" required, "Verlauf" optional) plus the user's decisions
/// from the preview: a status for each unknown status value and an application row for history rows whose company has
/// several applications. The same request is sent to preview and import, so the import writes what the preview showed.
/// </summary>
public sealed record ImportRequest(
    byte[] Applications,
    byte[]? History = null,
    IReadOnlyDictionary<string, ApplicationStatus>? StatusMappings = null,
    IReadOnlyList<HistoryAssignment>? HistoryAssignments = null);

/// <summary>Assigns a history row to an application row of the "Bewerbungen" file; no application row skips it.</summary>
public sealed record HistoryAssignment(int HistoryRow, int? ApplicationRow);

public enum ImportRowAction
{
    Create,
    Skip,
    Error,
    NeedsDecision,
}

/// <summary>A problem or hint for a file or row. <c>Code</c> is stable for the UI; column and value give context.</summary>
public sealed record ImportProblem(string Code, string? Column = null, string? Value = null);

public sealed record ImportApplicationRow(
    int Row,
    string Company,
    string? Title,
    string? Status,
    ApplicationStatus? MappedStatus,
    DateOnly? AppliedOn,
    ImportRowAction Action,
    bool NewCompany,
    IReadOnlyList<ImportProblem> Problems);

/// <summary>
/// One row of the "Verlauf" file. <c>ApplicationRow</c> is the assigned row of the "Bewerbungen" file;
/// <c>CandidateRows</c> are the rows of the company's applications to choose from when there are several.
/// </summary>
public sealed record ImportHistoryRow(
    int Row,
    DateOnly? Date,
    string Company,
    string? Type,
    HistoryEntryType? MappedType,
    ImportRowAction Action,
    int? ApplicationRow,
    IReadOnlyList<int> CandidateRows,
    IReadOnlyList<ImportProblem> Problems);

/// <summary>What the import creates (preview) or created (import).</summary>
public sealed record ImportSummary(
    int Companies,
    int Contacts,
    int Applications,
    int Postings,
    int HistoryEntries,
    int SkippedApplications,
    int SkippedHistoryEntries);

/// <summary>
/// Result of the analysis. <c>UnknownStatuses</c> are the status values of the file that need a mapping (mapped
/// already or not); <c>CanImport</c> is true when there are no file problems and no open decisions.
/// </summary>
public sealed record ImportPreview(
    ImportSummary Summary,
    IReadOnlyList<ImportProblem> FileProblems,
    IReadOnlyList<string> UnknownStatuses,
    IReadOnlyList<ImportApplicationRow> Applications,
    IReadOnlyList<ImportHistoryRow> History,
    bool CanImport);

public static class ImportProblemCodes
{
    public const string EmptyFile = "empty_file";
    public const string MissingColumn = "missing_column";
    public const string MissingCompany = "missing_company";
    public const string MissingDate = "missing_date";
    public const string InvalidDate = "invalid_date";
    public const string InvalidNumber = "invalid_number";
    public const string InvalidInterest = "invalid_interest";
    public const string InvalidUrl = "invalid_url";
    public const string UnknownStatus = "unknown_status";
    public const string UnknownType = "unknown_type";
    public const string Duplicate = "duplicate";
    public const string NoApplication = "no_application";
    public const string SeveralApplications = "several_applications";
    public const string SkippedByUser = "skipped_by_user";
    public const string AlreadyImported = "already_imported";
    public const string Invalid = "invalid";
}
