using JobTrail.Application.Persistence;
using JobTrail.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace JobTrail.Application.Calendar;

internal sealed class CalendarService(IJobTrailDbContext db) : ICalendarService
{
    /// <summary>A calendar shows a month with the days around it; longer ranges are refused.</summary>
    public const int MaxDays = 62;

    public async Task<IReadOnlyList<CalendarEntry>> ListAsync(DateOnly first, DateOnly last, CancellationToken cancellationToken)
    {
        if (last < first || last.DayNumber - first.DayNumber > MaxDays)
        {
            throw new DomainException(DomainErrorCodes.OutOfRange, $"The range must start before it ends and span at most {MaxDays} days.");
        }

        // IncludeArchived switches the archive filter off for the whole query, so archived companies and postings join too.
        var applications = db.Applications.IncludeArchived().Where(a => a.ArchivedAt == null);
        var withNames =
            from a in applications
            join c in db.Companies on a.CompanyId equals c.Id
            join p in db.JobPostings on a.JobPostingId equals p.Id into postings
            from p in postings.DefaultIfEmpty()
            select new { Application = a, CompanyName = c.Name, Title = p == null ? null : p.Title };

        var nextSteps = await withNames
            .Where(x => x.Application.NextStepDue >= first && x.Application.NextStepDue <= last)
            .Select(x => new CalendarEntry(
                x.Application.NextStepDue!.Value,
                CalendarEntryKind.NextStep,
                x.Application.Id,
                x.CompanyName,
                x.Title,
                x.Application.Status,
                x.Application.NextStep,
                null,
                null))
            .ToListAsync(cancellationToken);

        // Flat joins: SQLite cannot translate a nested projection over the history (it would need APPLY).
        var history = await (
            from a in applications
            from e in a.History
            where e.OccurredOn >= first && e.OccurredOn <= last
            join c in db.Companies on a.CompanyId equals c.Id
            join p in db.JobPostings on a.JobPostingId equals p.Id into postings
            from p in postings.DefaultIfEmpty()
            select new CalendarEntry(
                e.OccurredOn,
                CalendarEntryKind.History,
                a.Id,
                c.Name,
                p == null ? null : p.Title,
                a.Status,
                e.Content,
                e.Type,
                e.Id))
            .ToListAsync(cancellationToken);

        return nextSteps.Concat(history)
            .OrderBy(e => e.Date)
            .ThenBy(e => e.Kind)
            .ThenBy(e => e.CompanyName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }
}
