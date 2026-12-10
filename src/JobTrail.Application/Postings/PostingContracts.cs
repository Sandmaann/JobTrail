namespace JobTrail.Application.Postings;

public sealed record JobPostingResponse(
    Guid Id,
    Guid CompanyId,
    string Title,
    string? Location,
    string? Remote,
    string? Salary,
    string? Description,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ArchivedAt,
    IReadOnlyList<SightingResponse> Sightings);

/// <summary>
/// One posting in a company's list. <c>Url</c> is the link of the first sighting that has one; <c>ApplicationIds</c> are
/// the applications for this posting, archived ones included.
/// </summary>
public sealed record JobPostingSummary(
    Guid Id,
    string Title,
    string? Location,
    string? Url,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ArchivedAt,
    IReadOnlyList<Guid> ApplicationIds);

public sealed record SightingResponse(Guid Id, string Source, string? Url, DateTimeOffset SeenAt);

public sealed record JobPostingInput(
    string Title,
    string? Location = null,
    string? Remote = null,
    string? Salary = null,
    string? Description = null);

/// <summary>A new posting entered together with an application, with the link where it was found.</summary>
public sealed record NewJobPostingInput(
    string Title,
    string? Location = null,
    string? Remote = null,
    string? Salary = null,
    string? Description = null,
    string? Url = null,
    string? Source = null);

public sealed record SightingInput(string Source, string? Url = null);
