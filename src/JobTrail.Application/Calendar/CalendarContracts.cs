using JobTrail.Domain.Applications;

namespace JobTrail.Application.Calendar;

/// <summary>What a calendar entry stands for.</summary>
public enum CalendarEntryKind
{
    /// <summary>The current next step of an application, on its due date.</summary>
    NextStep = 0,

    /// <summary>A history entry, on the day it happened or is planned.</summary>
    History = 1,
}

/// <summary>
/// One entry in the calendar. <c>HistoryType</c> and <c>HistoryEntryId</c> are set for history entries only; <c>Text</c> is
/// the next step or the content of the history entry.
/// </summary>
public sealed record CalendarEntry(
    DateOnly Date,
    CalendarEntryKind Kind,
    Guid ApplicationId,
    string CompanyName,
    string? Title,
    ApplicationStatus Status,
    string? Text,
    HistoryEntryType? HistoryType = null,
    Guid? HistoryEntryId = null);

public interface ICalendarService
{
    /// <summary>Next steps and history entries of active applications from <paramref name="first"/> to <paramref name="last"/>, both inclusive.</summary>
    Task<IReadOnlyList<CalendarEntry>> ListAsync(DateOnly first, DateOnly last, CancellationToken cancellationToken);
}
