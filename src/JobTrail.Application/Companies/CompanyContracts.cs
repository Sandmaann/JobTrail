using JobTrail.Domain.Companies;

namespace JobTrail.Application.Companies;

public sealed record CompanyQuery(bool IncludeArchived = false, string? Search = null);

public sealed record CompanySummary(
    Guid Id,
    string Name,
    CompanyKind Kind,
    string? Location,
    int? Rating,
    int ActiveApplicationCount,
    DateTimeOffset? ArchivedAt);

public sealed record CompanyResponse(
    Guid Id,
    string Name,
    CompanyKind Kind,
    string? Location,
    string? Website,
    string? Notes,
    int? Rating,
    DateTimeOffset? ArchivedAt,
    IReadOnlyList<ContactResponse> Contacts);

public sealed record ContactResponse(
    Guid Id,
    Guid CompanyId,
    string Name,
    string? Role,
    string? Email,
    string? Phone,
    string? Notes,
    DateTimeOffset? ArchivedAt);

public sealed record CompanyInput(
    string Name,
    CompanyKind Kind = CompanyKind.Employer,
    string? Location = null,
    string? Website = null,
    string? Notes = null,
    int? Rating = null);

/// <summary>
/// Merges the company <c>SourceId</c> into the company of the route. <c>Result</c> holds the field values chosen in the
/// comparison; contacts, postings and applications move over and the source company is deleted.
/// </summary>
public sealed record MergeCompaniesInput(Guid SourceId, CompanyInput Result);

public sealed record ContactInput(
    string Name,
    string? Role = null,
    string? Email = null,
    string? Phone = null,
    string? Notes = null);
