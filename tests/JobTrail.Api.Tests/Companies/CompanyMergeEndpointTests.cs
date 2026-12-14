using System.Net;
using System.Net.Http.Json;
using JobTrail.Api.Tests.Infrastructure;
using JobTrail.Application.Activity;
using JobTrail.Application.Applications;
using JobTrail.Application.Capture;
using JobTrail.Application.Companies;
using JobTrail.Application.Postings;
using JobTrail.Domain.Activity;
using JobTrail.Domain.Applications;
using JobTrail.Domain.Companies;

namespace JobTrail.Api.Tests.Companies;

public sealed class CompanyMergeEndpointTests : IAsyncLifetime
{
    private SignedInApi _api = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient Client => _api.Client;

    public async ValueTask InitializeAsync() => _api = await SignedInApi.StartAsync(Ct);

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task Merge_moves_records_applies_chosen_fields_and_deletes_the_source()
    {
        var target = await CaptureAsync(new CaptureRequest("Muster GmbH", "Software Developer", Application: new CaptureApplicationInput(ApplicationStatus.Applied)));
        var source = await CaptureAsync(new CaptureRequest("Muster Group", "Data Analyst"));
        await Client.PostAsJsonAsync($"/api/companies/{source.CompanyId}/contacts", new ContactInput("Alex Example"), SignedInApi.Json, Ct);

        var merged = await MergeAsync(target.CompanyId, new MergeCompaniesInput(
            source.CompanyId, new CompanyInput("Muster Group", CompanyKind.Employer, "Example City; Sample Town", Rating: 4)));

        Assert.Equal(("Muster Group", "Example City; Sample Town", 4), (merged.Name, merged.Location, merged.Rating));
        Assert.Equal("Alex Example", Assert.Single(merged.Contacts).Name);
        var postings = await (await Client.GetAsync($"/api/postings?companyId={target.CompanyId}", Ct)).ReadAsync<List<JobPostingSummary>>(Ct);
        Assert.Equal(2, postings.Count);
        var applications = await (await Client.GetAsync($"/api/applications?companyId={target.CompanyId}", Ct)).ReadAsync<List<ApplicationSummary>>(Ct);
        Assert.Single(applications);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync($"/api/companies/{source.CompanyId}", Ct)).StatusCode);
    }

    [Fact]
    public async Task Both_old_names_find_the_merged_company()
    {
        var target = await CaptureAsync(new CaptureRequest("Muster GmbH", "Software Developer"));
        var source = await CaptureAsync(new CaptureRequest("Muster Group", "Data Analyst"));
        await MergeAsync(target.CompanyId, new MergeCompaniesInput(source.CompanyId, new CompanyInput("Muster Holding")));

        var byOldSourceName = await CaptureAsync(new CaptureRequest("Muster Group AG", "Team Lead"));
        var byOldTargetName = await CaptureAsync(new CaptureRequest("Muster GmbH", "Tester"));

        Assert.Equal((target.CompanyId, false), (byOldSourceName.CompanyId, byOldSourceName.CompanyCreated));
        Assert.Equal(target.CompanyId, byOldTargetName.CompanyId);
    }

    [Fact]
    public async Task Merge_is_recorded_as_one_activity_entry()
    {
        var target = await CaptureAsync(new CaptureRequest("Muster GmbH", "Software Developer"));
        var source = await CaptureAsync(new CaptureRequest("Muster Group", "Data Analyst"));

        await MergeAsync(target.CompanyId, new MergeCompaniesInput(source.CompanyId, new CompanyInput("Muster GmbH")));

        var page = await (await Client.GetAsync("/api/activity?action=Merged", Ct)).ReadAsync<ActivityPage>(Ct);
        var entry = Assert.Single(page.Items);
        Assert.Contains(new ActivityChange("MergedCompany", null, "Muster Group"), entry.Changes);
        Assert.Contains(new ActivityChange("Postings", null, "1"), entry.Changes);
        var all = await (await Client.GetAsync("/api/activity?pageSize=100", Ct)).ReadAsync<ActivityPage>(Ct);
        Assert.DoesNotContain(all.Items, i => i.Action is ActivityAction.Changed or ActivityAction.Deleted);
    }

    [Fact]
    public async Task A_company_cannot_be_merged_into_itself()
    {
        var target = await CaptureAsync(new CaptureRequest("Muster GmbH", "Software Developer"));

        var response = await Client.PostAsJsonAsync($"/api/companies/{target.CompanyId}/merge",
            new MergeCompaniesInput(target.CompanyId, new CompanyInput("Muster GmbH")), SignedInApi.Json, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Moving_a_posting_takes_its_applications_and_reports_an_empty_old_company()
    {
        var target = await CaptureAsync(new CaptureRequest("Muster GmbH", "Software Developer"));
        var source = await CaptureAsync(new CaptureRequest("Muster Group", "Data Analyst", Application: new CaptureApplicationInput(ApplicationStatus.Applied)));

        var moved = await MoveAsync(source.PostingId, target.CompanyId);

        Assert.Equal((target.CompanyId, source.CompanyId, true), (moved.Posting.CompanyId, moved.PreviousCompanyId, moved.PreviousCompanyIsEmpty));
        var application = await (await Client.GetAsync($"/api/applications/{source.ApplicationId}", Ct)).ReadAsync<ApplicationResponse>(Ct);
        Assert.Equal(target.CompanyId, application.Company.Id);
        var page = await (await Client.GetAsync("/api/activity?action=Moved", Ct)).ReadAsync<ActivityPage>(Ct);
        Assert.Equal([new ActivityChange("Company", "Muster Group", "Muster GmbH")], Assert.Single(page.Items).Changes);
    }

    [Fact]
    public async Task Old_company_with_other_records_is_not_reported_empty()
    {
        var target = await CaptureAsync(new CaptureRequest("Muster GmbH", "Software Developer"));
        var source = await CaptureAsync(new CaptureRequest("Muster Group", "Data Analyst"));
        await CaptureAsync(new CaptureRequest("Muster Group", "Team Lead"));

        var moved = await MoveAsync(source.PostingId, target.CompanyId);

        Assert.False(moved.PreviousCompanyIsEmpty);
    }

    [Fact]
    public async Task Moving_to_an_unknown_company_is_a_bad_request()
    {
        var posting = await CaptureAsync(new CaptureRequest("Muster GmbH", "Software Developer"));

        var response = await Client.PostAsJsonAsync($"/api/postings/{posting.PostingId}/move", new MovePostingInput(Guid.NewGuid()), SignedInApi.Json, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private async Task<CaptureResult> CaptureAsync(CaptureRequest request) =>
        await (await Client.PostAsJsonAsync("/api/capture", request, SignedInApi.Json, Ct)).ReadAsync<CaptureResult>(Ct);

    private async Task<CompanyResponse> MergeAsync(Guid targetId, MergeCompaniesInput input) =>
        await (await Client.PostAsJsonAsync($"/api/companies/{targetId}/merge", input, SignedInApi.Json, Ct)).ReadAsync<CompanyResponse>(Ct);

    private async Task<MovePostingResult> MoveAsync(Guid postingId, Guid companyId) =>
        await (await Client.PostAsJsonAsync($"/api/postings/{postingId}/move", new MovePostingInput(companyId), SignedInApi.Json, Ct)).ReadAsync<MovePostingResult>(Ct);
}
