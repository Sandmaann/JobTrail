using System.Net;
using System.Net.Http.Json;
using JobTrail.Api.Tests.Infrastructure;
using JobTrail.Application.Applications;
using JobTrail.Application.Companies;
using JobTrail.Application.Postings;
using JobTrail.Domain.Applications;
using CompanyInput = JobTrail.Application.Companies.CompanyInput;

namespace JobTrail.Api.Tests.Applications;

public sealed class ApplicationEndpointTests : IAsyncLifetime
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.Now);

    private SignedInApi _api = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient Client => _api.Client;

    public async ValueTask InitializeAsync() => _api = await SignedInApi.StartAsync(Ct);

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task Anonymous_requests_are_rejected()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.Anonymous.GetAsync("/api/applications", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.Anonymous.GetAsync("/api/applications/due", Ct)).StatusCode);
    }

    [Fact]
    public async Task Create_with_new_company_and_new_posting()
    {
        var response = await Client.PostAsJsonAsync("/api/applications", new CreateApplicationInput(
            new ApplicationInput(Source: "Job portal", PostedSalary: 65000, AppliedOn: Today, Interest: 4, NextStep: "Wait for feedback", NextStepDue: Today.AddDays(14)),
            ApplicationStatus.Applied,
            NewCompany: new NewCompanyInput("Example Software GmbH"),
            NewPosting: new NewJobPostingInput("Software Developer", "Example City", "hybrid", "60–70k", "Build things.", "https://jobs.example.com/1", "LinkedIn")), SignedInApi.Json, Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var application = await response.ReadAsync<ApplicationResponse>(Ct);
        Assert.Equal("Example Software GmbH", application.Company.Name);
        Assert.Equal("Software Developer", application.Posting!.Title);
        var sighting = Assert.Single(application.Posting.Sightings);
        Assert.Equal(("LinkedIn", "https://jobs.example.com/1"), (sighting.Source, sighting.Url));
        Assert.Equal(ApplicationStatus.Applied, application.Status);
        Assert.Equal(
            [
                ApplicationStatus.Interview, ApplicationStatus.TechnicalInterview, ApplicationStatus.FurtherInterview,
                ApplicationStatus.Offer, ApplicationStatus.Rejected, ApplicationStatus.Withdrawn,
            ],
            application.NextStatuses);
        Assert.Equal(4, application.Interest);
        Assert.Equal(65000, application.PostedSalary);
        Assert.Equal($"/api/applications/{application.Id}", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Create_unsolicited_application_for_existing_company()
    {
        var company = await CreateCompanyAsync("Example Software GmbH");

        var application = await CreateAsync(new CreateApplicationInput(new ApplicationInput(), ApplicationStatus.Preparing, company.Id));

        Assert.Null(application.Posting);
        Assert.Equal(company.Id, application.Company.Id);
        Assert.Equal(ApplicationStatus.Preparing, application.Status);
    }

    [Fact]
    public async Task New_posting_without_link_has_no_sighting()
    {
        var application = await CreateAsync(new CreateApplicationInput(
            new ApplicationInput(), NewCompany: new NewCompanyInput("Example Software GmbH"), NewPosting: new NewJobPostingInput("Developer")));

        Assert.Empty(application.Posting!.Sightings);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task Company_must_be_given_exactly_once(bool withId, bool withNew)
    {
        var company = await CreateCompanyAsync("Example Software GmbH");

        var response = await Client.PostAsJsonAsync("/api/applications", new CreateApplicationInput(
            new ApplicationInput(), CompanyId: withId ? company.Id : null, NewCompany: withNew ? new NewCompanyInput("Other Example AG") : null), SignedInApi.Json, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Unknown_company_and_foreign_posting_are_rejected()
    {
        var unknownCompany = await Client.PostAsJsonAsync("/api/applications", new CreateApplicationInput(new ApplicationInput(), CompanyId: Guid.NewGuid()), SignedInApi.Json, Ct);
        Assert.Equal("invalid_reference", await unknownCompany.ProblemCodeAsync(Ct));

        var first = await CreateAsync(new CreateApplicationInput(new ApplicationInput(), NewCompany: new NewCompanyInput("First Example GmbH"), NewPosting: new NewJobPostingInput("Developer")));
        var other = await CreateCompanyAsync("Other Example AG");
        var foreignPosting = await Client.PostAsJsonAsync("/api/applications", new CreateApplicationInput(
            new ApplicationInput(), CompanyId: other.Id, JobPostingId: first.Posting!.Id), SignedInApi.Json, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, foreignPosting.StatusCode);
        Assert.Equal("invalid_reference", await foreignPosting.ProblemCodeAsync(Ct));
    }

    [Fact]
    public async Task Unknown_contact_is_rejected()
    {
        var response = await Client.PostAsJsonAsync("/api/applications", new CreateApplicationInput(
            new ApplicationInput(ContactPersonId: Guid.NewGuid()), NewCompany: new NewCompanyInput("Example Software GmbH")), SignedInApi.Json, Ct);

        Assert.Equal("invalid_reference", await response.ProblemCodeAsync(Ct));
    }

    [Fact]
    public async Task Update_changes_details_and_keeps_the_posting()
    {
        var application = await CreateAsync(new CreateApplicationInput(
            new ApplicationInput(Notes: "First"), NewCompany: new NewCompanyInput("Example Software GmbH"), NewPosting: new NewJobPostingInput("Developer")));

        var updated = await (await Client.PutAsJsonAsync($"/api/applications/{application.Id}",
            new ApplicationInput(Notes: "Second", SalaryExpectation: 70000, DocumentsSent: "CV"), SignedInApi.Json, Ct)).ReadAsync<ApplicationResponse>(Ct);

        Assert.Equal("Second", updated.Notes);
        Assert.Equal(70000, updated.SalaryExpectation);
        Assert.Equal(application.Posting!.Id, updated.Posting!.Id);
    }

    [Fact]
    public async Task Status_follows_the_workflow()
    {
        var application = await CreateAsync(new CreateApplicationInput(new ApplicationInput(), NewCompany: new NewCompanyInput("Example Software GmbH")));

        var interview = await (await Client.PostAsJsonAsync($"/api/applications/{application.Id}/status",
            new ChangeStatusInput(ApplicationStatus.Interview), SignedInApi.Json, Ct)).ReadAsync<ApplicationResponse>(Ct);
        Assert.Equal(ApplicationStatus.Interview, interview.Status);

        var back = await Client.PostAsJsonAsync($"/api/applications/{application.Id}/status", new ChangeStatusInput(ApplicationStatus.Preparing), SignedInApi.Json, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, back.StatusCode);
        Assert.Equal("invalid_status_transition", await back.ProblemCodeAsync(Ct));
    }

    [Fact]
    public async Task History_entries_update_next_step_and_last_contact()
    {
        var application = await CreateAsync(new CreateApplicationInput(
            new ApplicationInput(NextStep: "Wait", NextStepDue: Today.AddDays(10)), NewCompany: new NewCompanyInput("Example Software GmbH")));

        var withCall = await AddHistoryAsync(application.Id, new HistoryEntryInput(
            Today.AddDays(-2), HistoryEntryType.Call, HistoryDirection.Incoming, Participant: "Recruiter", Content: "Invited", Feedback: "Went well",
            NextStep: "Prepare interview", NextStepDue: Today.AddDays(3)));
        Assert.Equal("Prepare interview", withCall.NextStep);
        Assert.Equal(Today.AddDays(3), withCall.NextStepDue);
        Assert.Equal(Today.AddDays(-2), withCall.LastContactOn);

        var call = Assert.Single(withCall.History);
        var withReply = await AddHistoryAsync(application.Id, new HistoryEntryInput(
            Today.AddDays(-1), HistoryEntryType.Mail, HistoryDirection.Outgoing, Content: "Confirmed", InReplyToId: call.Id));
        Assert.Equal(Today.AddDays(-1), withReply.History[0].OccurredOn);
        Assert.Equal(call.Id, withReply.History[0].InReplyToId);

        var edited = await (await Client.PutAsJsonAsync($"/api/applications/{application.Id}/history/{call.Id}",
            new HistoryEntryInput(Today.AddDays(-2), HistoryEntryType.Interview, HistoryDirection.Incoming, Content: "Video call"), SignedInApi.Json, Ct)).ReadAsync<ApplicationResponse>(Ct);
        Assert.Equal(HistoryEntryType.Interview, edited.History.Single(e => e.Id == call.Id).Type);

        var afterDelete = await (await Client.DeleteAsync($"/api/applications/{application.Id}/history/{call.Id}", Ct)).ReadAsync<ApplicationResponse>(Ct);
        Assert.Null(Assert.Single(afterDelete.History).InReplyToId);
    }

    [Fact]
    public async Task Unknown_history_entry_returns_not_found()
    {
        var application = await CreateAsync(new CreateApplicationInput(new ApplicationInput(), NewCompany: new NewCompanyInput("Example Software GmbH")));

        var response = await Client.DeleteAsync($"/api/applications/{application.Id}/history/{Guid.NewGuid()}", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task List_filters_by_status_hides_archived_and_sorts_by_due_date()
    {
        var company = await CreateCompanyAsync("Example Software GmbH");
        var later = await CreateAsync(new CreateApplicationInput(new ApplicationInput(NextStep: "Follow up", NextStepDue: Today.AddDays(20)), CompanyId: company.Id));
        var sooner = await CreateAsync(new CreateApplicationInput(new ApplicationInput(NextStep: "Call", NextStepDue: Today.AddDays(2)), CompanyId: company.Id));
        var noDate = await CreateAsync(new CreateApplicationInput(new ApplicationInput(), ApplicationStatus.Preparing, company.Id));
        var archived = await CreateAsync(new CreateApplicationInput(new ApplicationInput(), CompanyId: company.Id));
        (await Client.PostAsync($"/api/applications/{archived.Id}/archive", null, Ct)).EnsureSuccessStatusCode();

        Assert.Equal([sooner.Id, later.Id, noDate.Id], (await ListAsync("")).Select(a => a.Id));
        Assert.Equal([noDate.Id], (await ListAsync("?status=Preparing")).Select(a => a.Id));
        Assert.Contains(archived.Id, (await ListAsync("?includeArchived=true")).Select(a => a.Id));

        var row = (await ListAsync("")).Single(a => a.Id == sooner.Id);
        Assert.Equal(("Example Software GmbH", ApplicationStatus.Applied), (row.CompanyName, row.Status));
    }

    [Fact]
    public async Task Due_lists_overdue_and_upcoming_active_applications()
    {
        var company = await CreateCompanyAsync("Example Software GmbH");
        var overdue = await CreateAsync(new CreateApplicationInput(new ApplicationInput(NextStep: "Reply", NextStepDue: Today.AddDays(-1)), CompanyId: company.Id));
        var today = await CreateAsync(new CreateApplicationInput(new ApplicationInput(NextStep: "Call", NextStepDue: Today), CompanyId: company.Id));
        var inAWeek = await CreateAsync(new CreateApplicationInput(new ApplicationInput(NextStep: "Follow up", NextStepDue: Today.AddDays(7)), CompanyId: company.Id));
        await CreateAsync(new CreateApplicationInput(new ApplicationInput(NextStep: "Later", NextStepDue: Today.AddDays(8)), CompanyId: company.Id));
        var archived = await CreateAsync(new CreateApplicationInput(new ApplicationInput(NextStep: "Old", NextStepDue: Today.AddDays(-3)), CompanyId: company.Id));
        (await Client.PostAsync($"/api/applications/{archived.Id}/archive", null, Ct)).EnsureSuccessStatusCode();

        var due = await (await Client.GetAsync("/api/applications/due", Ct)).ReadAsync<List<DueApplication>>(Ct);

        Assert.Equal([overdue.Id, today.Id, inAWeek.Id], due.Select(d => d.Application.Id));
        Assert.Equal([true, false, false], due.Select(d => d.Overdue));
    }

    [Fact]
    public async Task Archive_restore_and_delete()
    {
        var application = await CreateAsync(new CreateApplicationInput(
            new ApplicationInput(), NewCompany: new NewCompanyInput("Example Software GmbH"), NewPosting: new NewJobPostingInput("Developer")));
        await AddHistoryAsync(application.Id, new HistoryEntryInput(Today, HistoryEntryType.Application, HistoryDirection.Outgoing));

        (await Client.PostAsync($"/api/applications/{application.Id}/archive", null, Ct)).EnsureSuccessStatusCode();
        Assert.NotNull((await GetAsync(application.Id)).ArchivedAt);
        (await Client.PostAsync($"/api/applications/{application.Id}/restore", null, Ct)).EnsureSuccessStatusCode();
        Assert.Null((await GetAsync(application.Id)).ArchivedAt);

        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync($"/api/applications/{application.Id}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync($"/api/applications/{application.Id}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Client.GetAsync($"/api/postings/{application.Posting!.Id}", Ct)).StatusCode);
    }

    [Fact]
    public async Task Posting_can_be_updated_and_get_more_sightings()
    {
        var application = await CreateAsync(new CreateApplicationInput(
            new ApplicationInput(), NewCompany: new NewCompanyInput("Example Software GmbH"), NewPosting: new NewJobPostingInput("Developer", Url: "https://jobs.example.com/1")));
        var postingId = application.Posting!.Id;

        var updated = await (await Client.PutAsJsonAsync($"/api/postings/{postingId}", new JobPostingInput("Senior Developer", Description: "Full text"), SignedInApi.Json, Ct)).ReadAsync<JobPostingResponse>(Ct);
        Assert.Equal(("Senior Developer", "Full text"), (updated.Title, updated.Description));

        var withSighting = await (await Client.PostAsJsonAsync($"/api/postings/{postingId}/sightings", new SightingInput("Company website", "https://example.com/careers/1"), SignedInApi.Json, Ct)).ReadAsync<JobPostingResponse>(Ct);
        Assert.Equal(2, withSighting.Sightings.Count);

        var badUrl = await Client.PostAsJsonAsync($"/api/postings/{postingId}/sightings", new SightingInput("Somewhere", "javascript:alert(1)"), SignedInApi.Json, Ct);
        Assert.Equal("invalid_url", await badUrl.ProblemCodeAsync(Ct));
    }

    [Fact]
    public async Task List_filters_by_company()
    {
        var first = await CreateCompanyAsync("First Example GmbH");
        var second = await CreateCompanyAsync("Second Example AG");
        var ofFirst = await CreateAsync(new CreateApplicationInput(new ApplicationInput(), CompanyId: first.Id));
        await CreateAsync(new CreateApplicationInput(new ApplicationInput(), CompanyId: second.Id));

        Assert.Equal([ofFirst.Id], (await ListAsync($"?companyId={first.Id}")).Select(a => a.Id));
    }

    [Fact]
    public async Task Postings_of_a_company_are_listed_with_link_and_applications()
    {
        var application = await CreateAsync(new CreateApplicationInput(
            new ApplicationInput(), NewCompany: new NewCompanyInput("Example Software GmbH"),
            NewPosting: new NewJobPostingInput("Developer", "Example City", Url: "https://jobs.example.com/1")));
        var companyId = application.Company.Id;
        var unlinked = await CreateAsync(new CreateApplicationInput(new ApplicationInput(), CompanyId: companyId, NewPosting: new NewJobPostingInput("Tester")));
        (await Client.DeleteAsync($"/api/applications/{unlinked.Id}", Ct)).EnsureSuccessStatusCode();
        await CreateAsync(new CreateApplicationInput(new ApplicationInput(), NewCompany: new NewCompanyInput("Other Example AG"), NewPosting: new NewJobPostingInput("Elsewhere")));

        var postings = await (await Client.GetAsync($"/api/postings?companyId={companyId}", Ct)).ReadAsync<List<JobPostingSummary>>(Ct);

        Assert.Equal(["Tester", "Developer"], postings.Select(p => p.Title));
        var developer = postings.Single(p => p.Title == "Developer");
        Assert.Equal(("Example City", "https://jobs.example.com/1"), (developer.Location, developer.Url));
        Assert.Equal([application.Id], developer.ApplicationIds);
        Assert.Empty(postings.Single(p => p.Title == "Tester").ApplicationIds);
    }

    private async Task<CompanyResponse> CreateCompanyAsync(string name) =>
        await (await Client.PostAsJsonAsync("/api/companies", new CompanyInput(name), SignedInApi.Json, Ct)).ReadAsync<CompanyResponse>(Ct);

    private async Task<ApplicationResponse> CreateAsync(CreateApplicationInput input) =>
        await (await Client.PostAsJsonAsync("/api/applications", input, SignedInApi.Json, Ct)).ReadAsync<ApplicationResponse>(Ct);

    private async Task<ApplicationResponse> GetAsync(Guid id) =>
        await (await Client.GetAsync($"/api/applications/{id}", Ct)).ReadAsync<ApplicationResponse>(Ct);

    private async Task<ApplicationResponse> AddHistoryAsync(Guid id, HistoryEntryInput input) =>
        await (await Client.PostAsJsonAsync($"/api/applications/{id}/history", input, SignedInApi.Json, Ct)).ReadAsync<ApplicationResponse>(Ct);

    private async Task<List<ApplicationSummary>> ListAsync(string query) =>
        await (await Client.GetAsync($"/api/applications{query}", Ct)).ReadAsync<List<ApplicationSummary>>(Ct);
}
