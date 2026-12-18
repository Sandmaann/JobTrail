using JobTrail.Domain.Postings;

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
    PostingStatus Status,
    PostingScore? Score,
    PostingFilter? Filter,
    PostingData Data,
    PostingSalaryEstimate? SalaryEstimate,
    IReadOnlyList<SightingResponse> Sightings);

/// <summary>How well a posting fits the search profile (0–100), with the reasons.</summary>
public sealed record PostingScore(int Value, string? Reasoning, string? Gaps, DateTimeOffset ScoredAt);

/// <summary>
/// How complete the posting's information is, with the note of the web research and when it ran (null until then).
/// </summary>
/// <summary>AI estimate of the yearly gross salary in euros, with reasoning and the pages used.</summary>
public sealed record PostingSalaryEstimate(
    int Min, int Max, string? Reasoning, IReadOnlyList<string> Sources, DateTimeOffset EstimatedAt);

public sealed record PostingData(PostingDataState State, string? Note, DateTimeOffset? ResearchedAt);

public sealed record ChangePostingStatusInput(PostingStatus Status);

/// <summary>Assigns a posting, with its sightings and applications, to another existing company.</summary>
public sealed record MovePostingInput(Guid CompanyId);

/// <summary>
/// The moved posting. <c>PreviousCompanyIsEmpty</c> is true when the old company has no contacts, postings or applications
/// left, so the UI can offer to delete it.
/// </summary>
public sealed record MovePostingResult(JobPostingResponse Posting, Guid PreviousCompanyId, bool PreviousCompanyIsEmpty);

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
    PostingStatus Status,
    IReadOnlyList<Guid> ApplicationIds);

/// <summary>
/// An interesting posting without any application (archived applications count too). <c>Url</c> is the link of the first
/// sighting that has one.
/// </summary>
public sealed record SavedPostingSummary(
    Guid Id,
    string Title,
    Guid CompanyId,
    string CompanyName,
    string? Location,
    string? Url,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ArchivedAt);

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

/// <summary>
/// A posting in the inbox: new postings from the job sources, or dismissed ones. <c>Url</c> is the link of the first
/// sighting that has one; <c>Sources</c> lists every source that found the posting. <c>State</c> ("NRW", "BY, BW") and
/// <c>DistanceKm</c> (from the search profile's place, rounded) come from the place list and are null for unknown places;
/// <c>Remote</c> is the remote share as the posting states it.
/// </summary>
public sealed record InboxPosting(
    Guid Id,
    string Title,
    Guid CompanyId,
    string CompanyName,
    string? Location,
    string? State,
    int? DistanceKm,
    string? Remote,
    string? Url,
    IReadOnlyList<string> Sources,
    DateTimeOffset CreatedAt,
    PostingStatus Status,
    PostingScore? Score,
    PostingFilter? Filter,
    PostingData Data);

/// <summary>Number of new postings in the inbox, for the navigation.</summary>
public sealed record InboxCount(int New);
