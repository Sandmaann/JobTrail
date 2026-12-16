using JobTrail.Application.Common;
using JobTrail.Application.Persistence;
using JobTrail.Application.Postings;
using JobTrail.Domain.Applications;
using JobTrail.Domain.Common;
using JobTrail.Domain.Companies;
using JobTrail.Domain.Postings;
using Microsoft.EntityFrameworkCore;

namespace JobTrail.Application.Applications;

internal sealed class JobApplicationService(IJobTrailDbContext db, TimeProvider time) : IJobApplicationService
{
    public async Task<IReadOnlyList<ApplicationSummary>> ListAsync(ApplicationQuery query, CancellationToken cancellationToken)
    {
        var applications = ActiveOrAll(query.IncludeArchived);
        if (query.Status is { } status)
        {
            applications = applications.Where(a => a.Status == status);
        }

        if (query.CompanyId is { } companyId)
        {
            applications = applications.Where(a => a.CompanyId == companyId);
        }

        // Sorted by due date (no due date last), then newest first.
        var summaries = await Summaries(applications).ToListAsync(cancellationToken);
        return summaries
            .OrderBy(a => a.NextStepDue ?? DateOnly.MaxValue)
            .ThenByDescending(a => a.AppliedOn ?? DateOnly.MinValue)
            .ToList();
    }

    public async Task<IReadOnlyList<DueApplication>> DueAsync(int days, CancellationToken cancellationToken)
    {
        var today = Today();
        var until = today.AddDays(days);
        var due = await Summaries(ActiveOrAll(includeArchived: false).Where(a => a.NextStepDue != null && a.NextStepDue <= until))
            .ToListAsync(cancellationToken);
        return due
            .OrderBy(a => a.NextStepDue)
            .Select(a => new DueApplication(a, a.NextStepDue < today))
            .ToList();
    }

    public async Task<ApplicationResponse> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await ToResponseAsync(await FindAsync(id, cancellationToken), cancellationToken);

    public async Task<ApplicationResponse> CreateAsync(CreateApplicationInput input, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var company = await ResolveCompanyAsync(input, cancellationToken);
        var postingId = await ResolvePostingAsync(input, company.Id, now, cancellationToken);

        var application = new JobApplication(company.Id, input.Status, now);
        await ApplyAsync(application, input.Details, postingId, cancellationToken);
        db.Applications.Add(application);
        await db.SaveChangesAsync(cancellationToken);
        return await ToResponseAsync(application, cancellationToken);
    }

    public async Task<ApplicationResponse> UpdateAsync(Guid id, ApplicationInput input, CancellationToken cancellationToken)
    {
        var application = await FindAsync(id, cancellationToken);
        await ApplyAsync(application, input, application.JobPostingId, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await ToResponseAsync(application, cancellationToken);
    }

    public async Task<ApplicationResponse> ChangeStatusAsync(Guid id, ApplicationStatus status, CancellationToken cancellationToken)
    {
        var application = await FindAsync(id, cancellationToken);
        application.ChangeStatus(status);
        await db.SaveChangesAsync(cancellationToken);
        return await ToResponseAsync(application, cancellationToken);
    }

    public async Task ArchiveAsync(Guid id, CancellationToken cancellationToken)
    {
        (await FindAsync(id, cancellationToken)).Archive(time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task RestoreAsync(Guid id, CancellationToken cancellationToken)
    {
        (await FindAsync(id, cancellationToken)).Restore();
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        db.Applications.Remove(await FindAsync(id, cancellationToken));
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<ApplicationResponse> AddHistoryEntryAsync(Guid id, HistoryEntryInput input, CancellationToken cancellationToken)
    {
        var application = await FindAsync(id, cancellationToken);
        await EnsureContactAsync(input.ContactId, cancellationToken);
        application.AddHistoryEntry(ToData(input));
        await db.SaveChangesAsync(cancellationToken);
        return await ToResponseAsync(application, cancellationToken);
    }

    public async Task<ApplicationResponse> UpdateHistoryEntryAsync(Guid id, Guid entryId, HistoryEntryInput input, CancellationToken cancellationToken)
    {
        var application = await FindAsync(id, cancellationToken);
        EnsureEntry(application, entryId);
        await EnsureContactAsync(input.ContactId, cancellationToken);
        application.UpdateHistoryEntry(entryId, ToData(input));
        await db.SaveChangesAsync(cancellationToken);
        return await ToResponseAsync(application, cancellationToken);
    }

    public async Task<ApplicationResponse> DeleteHistoryEntryAsync(Guid id, Guid entryId, CancellationToken cancellationToken)
    {
        var application = await FindAsync(id, cancellationToken);
        EnsureEntry(application, entryId);
        application.RemoveHistoryEntry(entryId);
        await db.SaveChangesAsync(cancellationToken);
        return await ToResponseAsync(application, cancellationToken);
    }

    public async Task<ApplicationResponse> CompleteReplyAsync(Guid id, CompleteReplyInput input, CancellationToken cancellationToken)
    {
        if (input.Incoming is null && input.Reply is null && input.Status is null)
        {
            throw new DomainException(DomainErrorCodes.Required, "A history entry or a status change is required.");
        }

        var application = await FindAsync(id, cancellationToken);
        Guid? incomingId = null;
        if (input.Incoming is { } incoming)
        {
            await EnsureContactAsync(incoming.ContactId, cancellationToken);
            incomingId = application.AddHistoryEntry(ToData(incoming with { Direction = HistoryDirection.Incoming })).Id;
        }

        if (input.Reply is { } reply)
        {
            await EnsureContactAsync(reply.ContactId, cancellationToken);
            application.AddHistoryEntry(ToData(reply with
            {
                Direction = HistoryDirection.Outgoing,
                InReplyToId = incomingId ?? reply.InReplyToId,
            }));
        }

        if (input.Status is { } status)
        {
            application.ChangeStatus(status);
        }

        await db.SaveChangesAsync(cancellationToken);
        return await ToResponseAsync(application, cancellationToken);
    }

    private DateOnly Today() => DateOnly.FromDateTime(time.GetLocalNow().DateTime);

    /// <summary>
    /// Applications with the archive filter switched off for the whole query (so archived companies and postings can be
    /// joined) and archived applications excluded explicitly unless requested.
    /// </summary>
    private IQueryable<JobApplication> ActiveOrAll(bool includeArchived)
    {
        var applications = db.Applications.IncludeArchived();
        return includeArchived ? applications : applications.Where(a => a.ArchivedAt == null);
    }

    /// <remarks>Expects a query from <see cref="ActiveOrAll"/>; companies and postings are joined whether archived or not.</remarks>
    private IQueryable<ApplicationSummary> Summaries(IQueryable<JobApplication> applications) =>
        from a in applications
        join c in db.Companies on a.CompanyId equals c.Id
        join p in db.JobPostings on a.JobPostingId equals p.Id into postings
        from p in postings.DefaultIfEmpty()
        select new ApplicationSummary(
            a.Id,
            c.Id,
            c.Name,
            p == null ? null : p.Title,
            a.Status,
            a.AppliedOn,
            a.Interest,
            a.NextStep,
            a.NextStepDue,
            a.History.Where(e => e.Direction != HistoryDirection.Internal).Max(e => (DateOnly?)e.OccurredOn),
            a.ArchivedAt);

    private async Task<Company> ResolveCompanyAsync(CreateApplicationInput input, CancellationToken cancellationToken)
    {
        switch (input)
        {
            case { CompanyId: { } companyId, NewCompany: null }:
                return await db.Companies.IncludeArchived().FirstOrDefaultAsync(c => c.Id == companyId, cancellationToken)
                    ?? throw InvalidReference("Company");
            case { CompanyId: null, NewCompany: { } newCompany }:
                var company = new Company(newCompany.Name, newCompany.Kind);
                db.Companies.Add(company);
                return company;
            default:
                throw new DomainException(DomainErrorCodes.Required, "Either an existing company or a new company is required.");
        }
    }

    private async Task<Guid?> ResolvePostingAsync(CreateApplicationInput input, Guid companyId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        switch (input)
        {
            case { JobPostingId: { } postingId, NewPosting: null }:
                var linked = await db.JobPostings.IncludeArchived().FirstOrDefaultAsync(p => p.Id == postingId && p.CompanyId == companyId, cancellationToken)
                    ?? throw InvalidReference("Job posting of this company");
                // applying to a posting from the inbox means it is interesting
                if (linked.Status != PostingStatus.Interesting)
                {
                    linked.ChangeStatus(PostingStatus.Interesting);
                }

                return postingId;
            case { JobPostingId: null, NewPosting: { } newPosting }:
                var posting = new JobPosting(
                    companyId,
                    new JobPostingDetails(newPosting.Title, newPosting.Location, newPosting.Remote, newPosting.Salary, newPosting.Description),
                    now);
                if (newPosting.Url is not null || newPosting.Source is not null)
                {
                    posting.AddSighting(newPosting.Source ?? PostingMapping.ManualSource, newPosting.Url, now);
                }

                db.JobPostings.Add(posting);
                return posting.Id;
            case { JobPostingId: null, NewPosting: null }:
                return null;
            default:
                throw new DomainException(DomainErrorCodes.InvalidReference, "Give either an existing posting or a new posting, not both.");
        }
    }

    private async Task ApplyAsync(JobApplication application, ApplicationInput input, Guid? postingId, CancellationToken cancellationToken)
    {
        await EnsureContactAsync(input.RecruiterContactId, cancellationToken);
        await EnsureContactAsync(input.ContactPersonId, cancellationToken);
        application.UpdateDetails(new ApplicationDetails(
            postingId,
            input.Source,
            input.RecruiterContactId,
            input.ContactPersonId,
            input.PostedSalary,
            input.SalaryExpectation,
            input.AppliedOn,
            input.DocumentsSent,
            input.Notes));
        application.SetInterest(input.Interest);
        application.SetNextStep(input.NextStep, input.NextStepDue);
    }

    private async Task EnsureContactAsync(Guid? contactId, CancellationToken cancellationToken)
    {
        if (contactId is { } id && !await db.Contacts.IncludeArchived().AnyAsync(c => c.Id == id, cancellationToken))
        {
            throw InvalidReference("Contact");
        }
    }

    private static void EnsureEntry(JobApplication application, Guid entryId)
    {
        if (application.History.All(e => e.Id != entryId))
        {
            throw new NotFoundException("History entry");
        }
    }

    private async Task<JobApplication> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Applications.IncludeArchived().FirstOrDefaultAsync(a => a.Id == id, cancellationToken)
        ?? throw new NotFoundException("Application");

    private async Task<ApplicationResponse> ToResponseAsync(JobApplication application, CancellationToken cancellationToken)
    {
        var company = await db.Companies.IncludeArchived().FirstAsync(c => c.Id == application.CompanyId, cancellationToken);
        var posting = application.JobPostingId is { } postingId
            ? await db.JobPostings.IncludeArchived().FirstOrDefaultAsync(p => p.Id == postingId, cancellationToken)
            : null;
        return new ApplicationResponse(
            application.Id,
            new CompanyReference(company.Id, company.Name, company.Kind),
            posting?.ToResponse(),
            application.Status,
            ApplicationStatusWorkflow.NextStatuses(application.Status),
            application.Source,
            application.RecruiterContactId,
            application.ContactPersonId,
            application.PostedSalary,
            application.SalaryExpectation,
            application.AppliedOn,
            application.Interest,
            application.NextStep,
            application.NextStepDue,
            application.LastContactOn,
            application.DocumentsSent,
            application.Notes,
            application.CreatedAt,
            application.ArchivedAt,
            application.History
                .OrderByDescending(e => e.OccurredOn)
                .Select(e => new HistoryEntryResponse(
                    e.Id, e.OccurredOn, e.Type, e.Direction, e.ContactId, e.Participant, e.Content, e.Feedback, e.NextStep, e.NextStepDue, e.InReplyToId))
                .ToList());
    }

    private static HistoryEntryData ToData(HistoryEntryInput input) => new(
        input.OccurredOn, input.Type, input.Direction, input.ContactId, input.Participant, input.Content, input.Feedback, input.NextStep, input.NextStepDue, input.InReplyToId);

    private static DomainException InvalidReference(string what) =>
        new(DomainErrorCodes.InvalidReference, $"{what} does not exist.");
}
