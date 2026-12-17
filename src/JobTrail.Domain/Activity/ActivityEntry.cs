using JobTrail.Domain.Common;

namespace JobTrail.Domain.Activity;

public enum ActivityAction
{
    Created,
    Changed,
    StatusChanged,
    Archived,
    Restored,
    Deleted,
    Imported,
    Captured,
    LoggedIn,
    LoginFailed,
    Revoked,
    Merged,
    Moved,
    Fetched,
}

public enum ActivityArea
{
    Application,
    HistoryEntry,
    Company,
    Contact,
    Posting,
    Import,
    Account,
    ApiToken,
    SearchProfile,
    CoverLetterProfile,
    MasterDocument,
    CoverLetterLayout,
    DocumentPackage,
}

/// <summary>One changed field: old and new value as text (null when empty).</summary>
public sealed record ActivityChange(string Field, string? OldValue, string? NewValue);

/// <summary>
/// One action in the app, for the activity history. <c>ApplicationId</c> and <c>CompanyId</c> tell which application and
/// company pages show the entry. Never contains secrets. Old entries are deleted after the configured retention period.
/// </summary>
public sealed class ActivityEntry : Entity
{
    /// <summary>Longest stored value of a changed field; longer values are cut.</summary>
    public const int MaxValueLength = 500;

    public ActivityEntry(
        DateTimeOffset createdAt,
        ActivityAction action,
        ActivityArea area,
        string? entityType = null,
        Guid? entityId = null,
        string? displayName = null,
        Guid? applicationId = null,
        Guid? companyId = null,
        IReadOnlyList<ActivityChange>? changes = null)
    {
        CreatedAt = createdAt;
        Action = action;
        Area = area;
        EntityType = Guard.Optional(entityType);
        EntityId = EntityType is null ? null : entityId;
        DisplayName = Cut(Guard.Optional(displayName));
        ApplicationId = applicationId;
        CompanyId = companyId;
        Changes = (changes ?? []).Select(c => c with { OldValue = Cut(c.OldValue), NewValue = Cut(c.NewValue) }).ToList();
    }

    private ActivityEntry()
    {
    }

    public DateTimeOffset CreatedAt { get; private set; }

    public ActivityAction Action { get; private set; }

    public ActivityArea Area { get; private set; }

    /// <summary>Type of the record, e.g. "JobApplication"; null for actions without a record (login).</summary>
    public string? EntityType { get; private set; }

    public Guid? EntityId { get; private set; }

    /// <summary>Readable name of the record at the time of the action, e.g. the company name.</summary>
    public string? DisplayName { get; private set; }

    public Guid? ApplicationId { get; private set; }

    public Guid? CompanyId { get; private set; }

    /// <summary>The changed fields; a list (not read-only) because EF Core maps it as a JSON collection.</summary>
    public List<ActivityChange> Changes { get; private set; } = [];

    private static string? Cut(string? value) =>
        value is { Length: > MaxValueLength } ? string.Concat(value.AsSpan(0, MaxValueLength - 1), "…") : value;
}
