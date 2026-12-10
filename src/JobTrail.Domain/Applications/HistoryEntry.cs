using JobTrail.Domain.Common;

namespace JobTrail.Domain.Applications;

/// <summary>
/// Editable data of a history entry. <c>Participant</c> is free text for whom it was with (e.g. "Online portal" when there is
/// no contact); <c>Feedback</c> is the own reflection (what went well, what was forgotten); <c>InReplyToId</c> is the entry
/// this one answers.
/// </summary>
public sealed record HistoryEntryData(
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

/// <summary>One event in the history of an application. Created and changed through <see cref="JobApplication"/>.</summary>
public sealed class HistoryEntry : Entity
{
    internal HistoryEntry(Guid applicationId, HistoryEntryData data)
    {
        ApplicationId = applicationId;
        Apply(data);
    }

    private HistoryEntry()
    {
    }

    public Guid ApplicationId { get; private set; }

    public DateOnly OccurredOn { get; private set; }

    public HistoryEntryType Type { get; private set; }

    public HistoryDirection Direction { get; private set; }

    public Guid? ContactId { get; private set; }

    public string? Participant { get; private set; }

    public string? Content { get; private set; }

    public string? Feedback { get; private set; }

    /// <summary>Next step as planned at the time of this entry (kept as a record).</summary>
    public string? NextStep { get; private set; }

    public DateOnly? NextStepDue { get; private set; }

    public Guid? InReplyToId { get; private set; }

    public HistoryEntryData Data => new(OccurredOn, Type, Direction, ContactId, Participant, Content, Feedback, NextStep, NextStepDue, InReplyToId);

    internal void Apply(HistoryEntryData data)
    {
        OccurredOn = data.OccurredOn;
        Type = data.Type;
        Direction = data.Direction;
        ContactId = data.ContactId;
        Participant = Guard.Optional(data.Participant);
        Content = Guard.Optional(data.Content);
        Feedback = Guard.Optional(data.Feedback);
        NextStep = Guard.Optional(data.NextStep);
        NextStepDue = data.NextStepDue;
        InReplyToId = data.InReplyToId;
    }

    internal void ClearReply() => InReplyToId = null;
}
