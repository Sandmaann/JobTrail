using JobTrail.Domain.Common;

namespace JobTrail.Domain.Applications;

/// <summary>
/// Editable data of an application. No <c>JobPostingId</c> means an unsolicited application; <c>Source</c> is where the job
/// was found (e.g. "LinkedIn"); <c>RecruiterContactId</c> is a contact at an agency; <c>ContactPersonId</c> a contact at the
/// employer. Salaries are yearly amounts in euros: as stated in the posting, and the own expectation if stated to the company.
/// <c>DocumentsSent</c> is free text until document packages exist.
/// </summary>
public sealed record ApplicationDetails(
    Guid? JobPostingId = null,
    string? Source = null,
    Guid? RecruiterContactId = null,
    Guid? ContactPersonId = null,
    int? PostedSalary = null,
    int? SalaryExpectation = null,
    DateOnly? AppliedOn = null,
    string? DocumentsSent = null,
    string? Notes = null);

public sealed class JobApplication : ArchivableEntity
{
    public const int MaxCoverLetterLength = 20000;

    private readonly List<HistoryEntry> _history = [];

    /// <summary>Creates an application. Any initial status is allowed, so existing applications can be entered or imported.</summary>
    public JobApplication(Guid companyId, ApplicationStatus status, DateTimeOffset createdAt, ApplicationDetails? details = null)
    {
        CompanyId = companyId;
        Status = status;
        CreatedAt = createdAt;
        UpdateDetails(details ?? new ApplicationDetails());
    }

    private JobApplication()
    {
    }

    public Guid CompanyId { get; private set; }

    /// <summary>Moves the application to another company, together with its posting.</summary>
    public void MoveTo(Guid companyId) => CompanyId = companyId;

    public Guid? JobPostingId { get; private set; }

    public string? Source { get; private set; }

    public Guid? RecruiterContactId { get; private set; }

    public Guid? ContactPersonId { get; private set; }

    public int? PostedSalary { get; private set; }

    public int? SalaryExpectation { get; private set; }

    public DateOnly? AppliedOn { get; private set; }

    public string? DocumentsSent { get; private set; }

    public string? Notes { get; private set; }

    public ApplicationStatus Status { get; private set; }

    /// <summary>Own interest in the job, 1 (low) to 5 (high).</summary>
    public int? Interest { get; private set; }

    /// <summary>Current next step; history entries keep the next step that was planned at their time.</summary>
    public string? NextStep { get; private set; }

    public DateOnly? NextStepDue { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Draft or final text of the cover letter, written by the AI and edited by hand.</summary>
    public string? CoverLetter { get; private set; }

    public DateTimeOffset? CoverLetterUpdatedAt { get; private set; }

    public IReadOnlyList<HistoryEntry> History => _history;

    /// <summary>Date of the latest contact with the company (history entries that are not internal).</summary>
    public DateOnly? LastContactOn =>
        _history.Where(e => e.Direction != HistoryDirection.Internal).Select(e => (DateOnly?)e.OccurredOn).Max();

    public ApplicationDetails Details =>
        new(JobPostingId, Source, RecruiterContactId, ContactPersonId, PostedSalary, SalaryExpectation, AppliedOn, DocumentsSent, Notes);

    public void UpdateDetails(ApplicationDetails details)
    {
        JobPostingId = details.JobPostingId;
        Source = Guard.Optional(details.Source);
        RecruiterContactId = details.RecruiterContactId;
        ContactPersonId = details.ContactPersonId;
        PostedSalary = Guard.NotNegative(details.PostedSalary, "Posted salary");
        SalaryExpectation = Guard.NotNegative(details.SalaryExpectation, "Salary expectation");
        AppliedOn = details.AppliedOn;
        DocumentsSent = Guard.Optional(details.DocumentsSent);
        Notes = Guard.Optional(details.Notes);
    }

    public void ChangeStatus(ApplicationStatus status)
    {
        if (!ApplicationStatusWorkflow.CanChange(Status, status))
        {
            throw new DomainException(DomainErrorCodes.InvalidStatusTransition, $"Status cannot change from {Status} to {status}.");
        }

        Status = status;
    }

    /// <summary>Replaces the cover letter; an empty text removes it.</summary>
    public void SetCoverLetter(string? text, DateTimeOffset updatedAt)
    {
        var letter = Guard.Optional(text);
        if (letter is { Length: > MaxCoverLetterLength })
        {
            throw new DomainException(
                DomainErrorCodes.OutOfRange, $"The cover letter must be at most {MaxCoverLetterLength} characters.");
        }

        CoverLetter = letter;
        CoverLetterUpdatedAt = letter is null ? null : updatedAt;
    }

    public void SetInterest(int? interest) => Interest = Guard.Range(interest, 1, 5, "Interest");

    public void SetNextStep(string? nextStep, DateOnly? due)
    {
        NextStep = Guard.Optional(nextStep);
        NextStepDue = NextStep is null ? null : due;
    }

    /// <summary>Adds an entry; if it has a next step, that becomes the application's current next step.</summary>
    public HistoryEntry AddHistoryEntry(HistoryEntryData data)
    {
        EnsureReplyTarget(data.InReplyToId, self: null);
        var entry = new HistoryEntry(Id, data);
        _history.Add(entry);
        if (entry.NextStep is not null)
        {
            SetNextStep(entry.NextStep, entry.NextStepDue);
        }

        return entry;
    }

    public void UpdateHistoryEntry(Guid entryId, HistoryEntryData data)
    {
        var entry = FindEntry(entryId);
        EnsureReplyTarget(data.InReplyToId, self: entryId);
        entry.Apply(data);
    }

    public void RemoveHistoryEntry(Guid entryId)
    {
        var entry = FindEntry(entryId);
        _history.Remove(entry);
        foreach (var reply in _history.Where(e => e.InReplyToId == entryId))
        {
            reply.ClearReply();
        }
    }

    private HistoryEntry FindEntry(Guid entryId) =>
        _history.FirstOrDefault(e => e.Id == entryId)
        ?? throw new DomainException(DomainErrorCodes.UnknownHistoryEntry, "History entry not found in this application.");

    private void EnsureReplyTarget(Guid? inReplyToId, Guid? self)
    {
        if (inReplyToId is { } target && (target == self || _history.All(e => e.Id != target)))
        {
            throw new DomainException(DomainErrorCodes.UnknownHistoryEntry, "A reply must refer to another entry of the same application.");
        }
    }
}
