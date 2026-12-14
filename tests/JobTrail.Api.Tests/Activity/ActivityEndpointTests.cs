using System.Net;
using System.Net.Http.Json;
using System.Text;
using JobTrail.Api.Tests.Infrastructure;
using JobTrail.Application.Activity;
using JobTrail.Application.Applications;
using JobTrail.Application.Capture;
using JobTrail.Application.Companies;
using JobTrail.Application.Import;
using JobTrail.Application.Postings;
using JobTrail.Domain.Activity;
using JobTrail.Domain.Applications;
using JobTrail.Domain.Postings;
using CompanyInput = JobTrail.Application.Companies.CompanyInput;

namespace JobTrail.Api.Tests.Activity;

public sealed class ActivityEndpointTests : IAsyncLifetime
{
    private SignedInApi _api = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient Client => _api.Client;

    public async ValueTask InitializeAsync() => _api = await SignedInApi.StartAsync(Ct);

    public async ValueTask DisposeAsync() => await _api.DisposeAsync();

    [Fact]
    public async Task Company_lifecycle_is_recorded_with_changed_fields()
    {
        var company = await PostAsync<CompanyResponse>("/api/companies", new CompanyInput("Example Software GmbH", Location: "Example City"));
        await Client.PutAsJsonAsync($"/api/companies/{company.Id}", new CompanyInput("Example Software AG", Location: "Example City", Rating: 4), SignedInApi.Json, Ct);
        await Client.PostAsync($"/api/companies/{company.Id}/archive", null, Ct);
        await Client.PostAsync($"/api/companies/{company.Id}/restore", null, Ct);

        var page = await ListAsync($"?companyId={company.Id}");

        Assert.Equal([ActivityAction.Restored, ActivityAction.Archived, ActivityAction.Changed, ActivityAction.Created], page.Items.Select(i => i.Action));
        Assert.All(page.Items, i => Assert.Equal((ActivityArea.Company, "Company", (Guid?)company.Id), (i.Area, i.EntityType, i.EntityId)));
        var changed = page.Items[2];
        Assert.Equal("Example Software AG", changed.DisplayName);
        Assert.Equal(
            [new ActivityChange("Name", "Example Software GmbH", "Example Software AG"), new ActivityChange("Rating", null, "4")],
            changed.Changes.OrderBy(c => c.Field));
        Assert.Equal((ActivityLinkTarget.Company, (Guid?)company.Id), (changed.LinkTarget, changed.LinkId));
        Assert.Equal(365, page.RetentionDays);
    }

    [Fact]
    public async Task Deleted_records_lose_their_link()
    {
        var company = await PostAsync<CompanyResponse>("/api/companies", new CompanyInput("Example Software GmbH"));

        await Client.DeleteAsync($"/api/companies/{company.Id}", Ct);

        var page = await ListAsync($"?companyId={company.Id}");
        Assert.Equal([ActivityAction.Deleted, ActivityAction.Created], page.Items.Select(i => i.Action));
        Assert.All(page.Items, i => Assert.Null(i.LinkTarget));
        Assert.Equal("Example Software GmbH", page.Items[0].DisplayName);
    }

    [Fact]
    public async Task Application_activity_includes_status_changes_and_history_entries()
    {
        var application = await PostAsync<ApplicationResponse>("/api/applications", new CreateApplicationInput(
            new ApplicationInput(), ApplicationStatus.Applied, NewCompany: new NewCompanyInput("Example Software GmbH"),
            NewPosting: new NewJobPostingInput("Software Developer")));
        await Client.PostAsJsonAsync($"/api/applications/{application.Id}/status", new ChangeStatusInput(ApplicationStatus.Interview), SignedInApi.Json, Ct);
        await Client.PostAsJsonAsync($"/api/applications/{application.Id}/history",
            new HistoryEntryInput(new DateOnly(2026, 12, 1), HistoryEntryType.Call, HistoryDirection.Incoming, Content: "Invitation"), SignedInApi.Json, Ct);

        var page = await ListAsync($"?applicationId={application.Id}");

        var status = Assert.Single(page.Items, i => i.Action == ActivityAction.StatusChanged);
        Assert.Equal("Example Software GmbH – Software Developer", status.DisplayName);
        Assert.Contains(new ActivityChange("Status", "Applied", "Interview"), status.Changes);
        var history = Assert.Single(page.Items, i => i.Area == ActivityArea.HistoryEntry);
        Assert.Equal((ActivityAction.Created, "Example Software GmbH – Software Developer: Call"), (history.Action, history.DisplayName));
        Assert.Equal((ActivityLinkTarget.Application, (Guid?)application.Id), (history.LinkTarget, history.LinkId));
        Assert.Contains(page.Items, i => i is { Area: ActivityArea.Application, Action: ActivityAction.Created });

        var forCompany = await ListAsync($"?companyId={application.Company.Id}");
        Assert.Contains(forCompany.Items, i => i.Area == ActivityArea.Company);
        Assert.Contains(forCompany.Items, i => i.Area == ActivityArea.Posting);
        Assert.Contains(forCompany.Items, i => i.Area == ActivityArea.HistoryEntry);
    }

    [Fact]
    public async Task Deleting_an_application_records_one_entry()
    {
        var application = await PostAsync<ApplicationResponse>("/api/applications", new CreateApplicationInput(
            new ApplicationInput(), NewCompany: new NewCompanyInput("Example Software GmbH")));
        await Client.PostAsJsonAsync($"/api/applications/{application.Id}/history",
            new HistoryEntryInput(new DateOnly(2026, 12, 1), HistoryEntryType.Note, HistoryDirection.Internal, Content: "Note"), SignedInApi.Json, Ct);

        await Client.DeleteAsync($"/api/applications/{application.Id}", Ct);

        var deletions = (await ListAsync("?action=Deleted")).Items;
        Assert.Equal(ActivityArea.Application, Assert.Single(deletions).Area);
    }

    [Fact]
    public async Task Capture_is_recorded_and_a_new_sighting_changes_the_posting()
    {
        var first = await PostAsync<CaptureResult>("/api/capture", new CaptureRequest("Example Software GmbH", "Software Developer", Source: "LinkedIn"));
        await PostAsync<CaptureResult>("/api/capture", new CaptureRequest("Example Software GmbH", "Software Developer", Source: "Company website", Url: "https://jobs.example.com/1"));

        var page = await ListAsync($"?companyId={first.CompanyId}");

        Assert.Contains(page.Items, i => i is { Area: ActivityArea.Company, Action: ActivityAction.Captured });
        Assert.Contains(page.Items, i => i is { Area: ActivityArea.Posting, Action: ActivityAction.Captured });
        var sighting = Assert.Single(page.Items, i => i is { Area: ActivityArea.Posting, Action: ActivityAction.Changed });
        Assert.Equal([new ActivityChange("Sighting", null, "Company website: https://jobs.example.com/1")], sighting.Changes);
        Assert.Equal((ActivityLinkTarget.Posting, (Guid?)first.PostingId), (sighting.LinkTarget, sighting.LinkId));
    }

    [Fact]
    public async Task Posting_status_changes_are_recorded()
    {
        var captured = await PostAsync<CaptureResult>("/api/capture", new CaptureRequest("Example Software GmbH", "Software Developer"));

        await PostAsync<JobPostingResponse>($"/api/postings/{captured.PostingId}/status", new ChangePostingStatusInput(PostingStatus.Dismissed));

        var page = await ListAsync($"?companyId={captured.CompanyId}");
        var change = Assert.Single(page.Items, i => i is { Area: ActivityArea.Posting, Action: ActivityAction.StatusChanged });
        Assert.Equal([new ActivityChange("Status", "Interesting", "Dismissed")], change.Changes);
    }

    [Fact]
    public async Task Import_is_recorded_with_a_summary()
    {
        const string header = "Nr.;Firma;Stelle;Ort;Remote;Quelle;Recruiter / Vermittler;Ansprechpartner;Kontakt (Mail/Tel.);Link Ausschreibung;"
            + "Gehalt laut Stelle (k€);Mein Wunsch genannt (k€);Beworben am;Status;Letzter Kontakt;Tage seit Kontakt;Nächster Schritt;"
            + "Fällig am;Unterlagen gesendet;Interesse (1–5);Notizen";
        var csv = Encoding.UTF8.GetBytes(header + "\r\n1;Example Software GmbH;Backend Developer;;;LinkedIn;;;;;;;03.11.2026;Beworben;;;;;;;\r\n");

        var response = await Client.PostAsJsonAsync("/api/import", new ImportRequest(csv), SignedInApi.Json, Ct);
        response.EnsureSuccessStatusCode();

        var imported = (await ListAsync("?action=Imported")).Items;
        var summary = Assert.Single(imported, i => i.Area == ActivityArea.Import);
        Assert.Contains(new ActivityChange("Applications", null, "1"), summary.Changes);
        Assert.Contains(imported, i => i.Area == ActivityArea.Application);
        Assert.Contains(imported, i => i.Area == ActivityArea.Company);
    }

    [Fact]
    public async Task Logins_are_recorded_without_credentials()
    {
        await _api.Anonymous.PostAsJsonAsync("/api/auth/login", new { email = "alex@example.org", password = "wrong password!", rememberMe = false }, Ct);
        await _api.Anonymous.PostAsJsonAsync("/api/auth/login", new { email = "alex@example.org", password = "correct horse battery", rememberMe = false }, Ct);

        var page = await ListAsync("?area=Account");

        Assert.Equal([ActivityAction.LoggedIn, ActivityAction.LoginFailed], page.Items.Select(i => i.Action));
        Assert.All(page.Items, i => Assert.Equal((null, null, (Guid?)null), (i.DisplayName, i.EntityType, i.EntityId)));
        Assert.All(page.Items, i => Assert.Empty(i.Changes));
    }

    [Fact]
    public async Task Search_period_and_paging()
    {
        var company = await PostAsync<CompanyResponse>("/api/companies", new CompanyInput("Example Software GmbH"));
        await PostAsync<CompanyResponse>("/api/companies", new CompanyInput("Sample Logistics AG"));
        await Client.PutAsJsonAsync($"/api/companies/{company.Id}", new CompanyInput("Example Software GmbH", Notes: "Remote friendly team"), SignedInApi.Json, Ct);

        Assert.Single((await ListAsync("?search=logistics")).Items);
        Assert.Single((await ListAsync("?search=friendly")).Items);
        var tomorrow = Uri.EscapeDataString(DateTimeOffset.UtcNow.AddDays(1).ToString("O"));
        Assert.Empty((await ListAsync($"?from={tomorrow}")).Items);
        Assert.Equal(3, (await ListAsync($"?to={tomorrow}&area=Company")).TotalCount);
        var page2 = await ListAsync("?area=Company&page=2&pageSize=2");
        Assert.Equal((3, 1), (page2.TotalCount, page2.Items.Count));
        Assert.Equal(HttpStatusCode.BadRequest, (await Client.GetAsync("/api/activity?pageSize=0", Ct)).StatusCode);
    }

    [Fact]
    public async Task Long_values_are_cut()
    {
        var saved = await PostAsync<CaptureResult>("/api/capture", new CaptureRequest("Example Software GmbH", "Software Developer"));

        await Client.PutAsJsonAsync($"/api/postings/{saved.PostingId}", new JobPostingInput("Software Developer", Description: new string('x', 2000)), SignedInApi.Json, Ct);

        var change = Assert.Single((await ListAsync("?action=Changed")).Items).Changes.Single(c => c.Field == "Description");
        Assert.Equal(ActivityEntry.MaxValueLength, change.NewValue!.Length);
        Assert.EndsWith("…", change.NewValue);
    }

    [Fact]
    public async Task Activity_requires_sign_in()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.Anonymous.GetAsync("/api/activity", Ct)).StatusCode);
    }

    private async Task<T> PostAsync<T>(string url, object body) =>
        await (await Client.PostAsJsonAsync(url, body, SignedInApi.Json, Ct)).ReadAsync<T>(Ct);

    private async Task<ActivityPage> ListAsync(string query) =>
        await (await Client.GetAsync($"/api/activity{query}", Ct)).ReadAsync<ActivityPage>(Ct);
}
