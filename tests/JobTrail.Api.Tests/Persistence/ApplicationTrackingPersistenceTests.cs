using JobTrail.Api.Tests.Infrastructure;
using JobTrail.Application.Persistence;
using JobTrail.Domain.Applications;
using JobTrail.Domain.Companies;
using JobTrail.Domain.Postings;
using JobTrail.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace JobTrail.Api.Tests.Persistence;

public sealed class ApplicationTrackingPersistenceTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 12, 0, 0, TimeSpan.FromHours(1));

    private readonly TempDataDirectory _data = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await using var context = CreateContext();
        await context.Database.MigrateAsync(Ct);
    }

    public ValueTask DisposeAsync()
    {
        _data.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Model_and_migrations_are_in_sync()
    {
        await using var context = CreateContext();

        Assert.False(context.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task Application_with_posting_contacts_and_history_round_trips()
    {
        var company = new Company("Example Software GmbH", CompanyKind.Employer);
        var agency = new Company("Sample Recruiting AG", CompanyKind.Agency);
        var contact = new Contact(company.Id, new ContactDetails("Erika Example", "Team lead", "erika@example.com"));
        var recruiter = new Contact(agency.Id, new ContactDetails("Max Sample", "Recruiter"));
        var posting = new JobPosting(company.Id, new JobPostingDetails("Software Developer", "Example City", "hybrid", "60–70k", "Build things."), Now);
        posting.AddSighting("Manual", "https://jobs.example.com/123", Now);
        var application = new JobApplication(company.Id, ApplicationStatus.Applied, Now, new ApplicationDetails(
            posting.Id, "Job portal", recruiter.Id, contact.Id, 65000, 70000, new DateOnly(2026, 12, 1), "Cover letter, CV", "Sounds good."));
        application.SetInterest(4);
        var mail = application.AddHistoryEntry(new HistoryEntryData(new DateOnly(2026, 12, 3), HistoryEntryType.Mail, HistoryDirection.Incoming, contact.Id, Content: "Invitation"));
        application.AddHistoryEntry(new HistoryEntryData(
            new DateOnly(2026, 12, 4), HistoryEntryType.Mail, HistoryDirection.Outgoing, contact.Id, "Erika", "Accepted", "Went well", "Interview", new DateOnly(2026, 12, 15), mail.Id));

        await using (var context = CreateContext())
        {
            context.AddRange(company, agency, contact, recruiter, posting, application);
            await context.SaveChangesAsync(Ct);
        }

        await using (var context = CreateContext())
        {
            var loaded = await context.Applications.SingleAsync(Ct);
            Assert.Equal(application.Details, loaded.Details);
            Assert.Equal(ApplicationStatus.Applied, loaded.Status);
            Assert.Equal(4, loaded.Interest);
            Assert.Equal("Interview", loaded.NextStep);
            Assert.Equal(new DateOnly(2026, 12, 15), loaded.NextStepDue);
            Assert.Equal(Now, loaded.CreatedAt);
            Assert.Equal(2, loaded.History.Count);
            Assert.Equal(mail.Id, loaded.History.Single(e => e.Direction == HistoryDirection.Outgoing).InReplyToId);
            Assert.Equal(new DateOnly(2026, 12, 4), loaded.LastContactOn);

            var loadedPosting = await context.JobPostings.SingleAsync(Ct);
            Assert.Equal(posting.Details, loadedPosting.Details);
            Assert.Equal("https://jobs.example.com/123", Assert.Single(loadedPosting.Sightings).Url);

            var loadedAgency = await context.Companies.SingleAsync(c => c.Id == agency.Id, Ct);
            Assert.Equal(CompanyKind.Agency, loadedAgency.Kind);
            Assert.Equal("sample recruiting", loadedAgency.NormalizedName);
        }
    }

    [Fact]
    public async Task Archived_records_are_hidden_unless_included()
    {
        var active = new Company("Active Example GmbH", CompanyKind.Employer);
        var archived = new Company("Archived Example GmbH", CompanyKind.Employer);
        archived.Archive(Now);
        await SaveAsync(active, archived);

        await using var context = CreateContext();
        Assert.Equal([active.Id], await context.Companies.Select(c => c.Id).ToListAsync(Ct));
        Assert.Equal(2, await context.Companies.IncludeArchived().CountAsync(Ct));
    }

    [Fact]
    public async Task Company_with_applications_cannot_be_deleted()
    {
        var company = new Company("Example Software GmbH", CompanyKind.Employer);
        await SaveAsync(company, new JobApplication(company.Id, ApplicationStatus.Applied, Now));

        await using var context = CreateContext();
        context.Companies.Remove(await context.Companies.SingleAsync(Ct));

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task Company_with_contacts_cannot_be_deleted()
    {
        var company = new Company("Example Software GmbH", CompanyKind.Employer);
        await SaveAsync(company, new Contact(company.Id, new ContactDetails("Erika Example")));

        await using var context = CreateContext();
        context.Companies.Remove(await context.Companies.SingleAsync(Ct));

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task Deleting_an_application_deletes_its_history()
    {
        var company = new Company("Example Software GmbH", CompanyKind.Employer);
        var application = new JobApplication(company.Id, ApplicationStatus.Applied, Now);
        application.AddHistoryEntry(new HistoryEntryData(new DateOnly(2026, 12, 1), HistoryEntryType.Application, HistoryDirection.Outgoing));
        await SaveAsync(company, application);

        await using (var context = CreateContext())
        {
            context.Applications.Remove(await context.Applications.SingleAsync(Ct));
            await context.SaveChangesAsync(Ct);
        }

        await using (var context = CreateContext())
        {
            Assert.Equal(0, await context.Set<HistoryEntry>().CountAsync(Ct));
            Assert.Equal(1, await context.Companies.CountAsync(Ct));
        }
    }

    [Fact]
    public async Task Deleting_a_contact_clears_references()
    {
        var company = new Company("Example Software GmbH", CompanyKind.Employer);
        var contact = new Contact(company.Id, new ContactDetails("Erika Example"));
        var application = new JobApplication(company.Id, ApplicationStatus.Applied, Now, new ApplicationDetails(ContactPersonId: contact.Id));
        application.AddHistoryEntry(new HistoryEntryData(new DateOnly(2026, 12, 1), HistoryEntryType.Call, HistoryDirection.Incoming, contact.Id));
        await SaveAsync(company, contact, application);

        await using (var context = CreateContext())
        {
            context.Contacts.Remove(await context.Contacts.SingleAsync(Ct));
            await context.SaveChangesAsync(Ct);
        }

        await using (var context = CreateContext())
        {
            var loaded = await context.Applications.SingleAsync(Ct);
            Assert.Null(loaded.ContactPersonId);
            Assert.Null(Assert.Single(loaded.History).ContactId);
        }
    }

    [Fact]
    public async Task Due_dates_and_timestamps_can_be_filtered_and_sorted()
    {
        var company = new Company("Example Software GmbH", CompanyKind.Employer);
        var later = new JobApplication(company.Id, ApplicationStatus.Applied, Now);
        later.SetNextStep("Follow up", new DateOnly(2026, 12, 20));
        var sooner = new JobApplication(company.Id, ApplicationStatus.Applied, Now.AddHours(1));
        sooner.SetNextStep("Call back", new DateOnly(2026, 12, 12));
        var none = new JobApplication(company.Id, ApplicationStatus.Applied, Now.AddHours(2));
        await SaveAsync(company, later, sooner, none);

        await using var context = CreateContext();
        var due = await context.Applications
            .Where(a => a.NextStepDue != null && a.NextStepDue <= new DateOnly(2026, 12, 31))
            .OrderBy(a => a.NextStepDue)
            .Select(a => a.Id)
            .ToListAsync(Ct);
        Assert.Equal([sooner.Id, later.Id], due);

        var newest = await context.Applications.OrderByDescending(a => a.CreatedAt).Select(a => a.Id).FirstAsync(Ct);
        Assert.Equal(none.Id, newest);
    }

    [Fact]
    public async Task Companies_can_be_found_by_normalized_name()
    {
        await SaveAsync(new Company("Example Software GmbH", CompanyKind.Employer));

        await using var context = CreateContext();
        var normalized = CompanyName.Normalize("example software");

        Assert.True(await context.Companies.AnyAsync(c => c.NormalizedName == normalized, Ct));
    }

    private async Task SaveAsync(params object[] entities)
    {
        await using var context = CreateContext();
        context.AddRange(entities);
        await context.SaveChangesAsync(Ct);
    }

    private JobTrailDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<JobTrailDbContext>().UseSqlite($"Data Source={_data.DatabaseFile}").Options);
}
