using JobTrail.Application.Postings;
using JobTrail.Domain.Applications;
using JobTrail.Domain.Companies;

namespace JobTrail.Application.Applications;

public sealed record ApplicationQuery(ApplicationStatus? Status = null, bool IncludeArchived = false, Guid? CompanyId = null);

/// <summary>One row of the applications list. <c>Title</c> is the posting title; empty for unsolicited applications.</summary>
public sealed record ApplicationSummary(
    Guid Id,
    Guid CompanyId,
    string CompanyName,
    string? Title,
    ApplicationStatus Status,
    DateOnly? AppliedOn,
    int? Interest,
    string? NextStep,
    DateOnly? NextStepDue,
    DateOnly? LastContactOn,
    DateTimeOffset? ArchivedAt);

public sealed record DueApplication(ApplicationSummary Application, bool Overdue);

public sealed record CompanyReference(Guid Id, string Name, CompanyKind Kind);

public sealed record ApplicationResponse(
    Guid Id,
    CompanyReference Company,
    JobPostingResponse? Posting,
    ApplicationStatus Status,
    IReadOnlyList<ApplicationStatus> NextStatuses,
    string? Source,
    Guid? RecruiterContactId,
    Guid? ContactPersonId,
    int? PostedSalary,
    int? SalaryExpectation,
    DateOnly? AppliedOn,
    int? Interest,
    string? NextStep,
    DateOnly? NextStepDue,
    DateOnly? LastContactOn,
    string? DocumentsSent,
    string? Notes,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ArchivedAt,
    IReadOnlyList<HistoryEntryResponse> History);

public sealed record HistoryEntryResponse(
    Guid Id,
    DateOnly OccurredOn,
    HistoryEntryType Type,
    HistoryDirection Direction,
    Guid? ContactId,
    string? Participant,
    string? Content,
    string? Feedback,
    string? NextStep,
    DateOnly? NextStepDue,
    Guid? InReplyToId);

/// <summary>Editable fields of an application; salaries are yearly amounts in euros.</summary>
public sealed record ApplicationInput(
    string? Source = null,
    Guid? RecruiterContactId = null,
    Guid? ContactPersonId = null,
    int? PostedSalary = null,
    int? SalaryExpectation = null,
    DateOnly? AppliedOn = null,
    int? Interest = null,
    string? NextStep = null,
    DateOnly? NextStepDue = null,
    string? DocumentsSent = null,
    string? Notes = null);

/// <summary>
/// A new application. Either <c>CompanyId</c> or <c>NewCompany</c> is given; optionally either an existing
/// <c>JobPostingId</c> of that company or a <c>NewPosting</c>. Without a posting it is an unsolicited application.
/// </summary>
public sealed record CreateApplicationInput(
    ApplicationInput Details,
    ApplicationStatus Status = ApplicationStatus.Applied,
    Guid? CompanyId = null,
    NewCompanyInput? NewCompany = null,
    Guid? JobPostingId = null,
    NewJobPostingInput? NewPosting = null);

public sealed record NewCompanyInput(string Name, CompanyKind Kind = CompanyKind.Employer);

public sealed record ChangeStatusInput(ApplicationStatus Status);

public sealed record HistoryEntryInput(
    DateOnly OccurredOn,
    HistoryEntryType Type,
    HistoryDirection Direction,
    Guid? ContactId = null,
    string? Participant = null,
    string? Content = null,
    string? Feedback = null,
    string? NextStep = null,
    DateOnly? NextStepDue = null,
    Guid? InReplyToId = null);

/// <summary>
/// A completed reply: the incoming message and the reply as history entries and a new status, each optional. The
/// direction of the entries is set by the server; the reply refers to the incoming entry when both are given.
/// </summary>
public sealed record CompleteReplyInput(HistoryEntryInput? Incoming, HistoryEntryInput? Reply, ApplicationStatus? Status = null);
