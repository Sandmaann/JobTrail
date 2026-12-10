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

public sealed record ContactInput(
    string Name,
    string? Role = null,
    string? Email = null,
    string? Phone = null,
    string? Notes = null);
