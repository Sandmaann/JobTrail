namespace JobTrail.Application.Common;

/// <summary>The requested record does not exist (or was deleted).</summary>
public sealed class NotFoundException(string entity) : Exception($"{entity} not found.")
{
    public string Entity { get; } = entity;
}

/// <summary>The request conflicts with the current data, e.g. deleting a company that still has applications.</summary>
public sealed class ConflictException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

/// <summary>Stable error codes of <see cref="ConflictException"/>.</summary>
public static class ConflictCodes
{
    public const string CompanyInUse = "company_in_use";

    /// <summary>The import still has file problems or open decisions; run the preview and resolve them first.</summary>
    public const string ImportUnresolved = "import_unresolved";

    /// <summary>Today's limit of this kind of AI work is used up; it can be raised for today.</summary>
    public const string BudgetExhausted = "budget_exhausted";

    /// <summary>A cover letter needs the CV from the cover letter settings.</summary>
    public const string CoverLetterCvMissing = "cover_letter_cv_missing";

    /// <summary>The application has no cover letter text to make a PDF from.</summary>
    public const string CoverLetterMissing = "cover_letter_missing";

    /// <summary>Template, fonts or sender name are missing in the cover letter layout.</summary>
    public const string CoverLetterLayoutIncomplete = "cover_letter_layout_incomplete";
}
