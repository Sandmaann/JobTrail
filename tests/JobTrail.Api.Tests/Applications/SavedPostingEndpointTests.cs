using System.Net;
using System.Net.Http.Json;
using JobTrail.Api.Tests.Infrastructure;
using JobTrail.Application.Applications;
using JobTrail.Application.Capture;
using JobTrail.Application.Postings;
using JobTrail.Domain.Applications;

namespace JobTrail.Api.Tests.Applications;

public sealed class SavedPostingEndpointTests : IAsyncLifetime
{
    private SignedInApi _api = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient Client => _api.Client;

    public async ValueTask InitializeAsync() => _api = await SignedInApi.StartAsync(Ct);

    public async ValueTask DisposeAsync() => await _api.DisposeAsync();

    [Fact]
    public async Task Lists_postings_without_application_newest_first()
    {
        var first = await CaptureAsync(new CaptureRequest("Example Software GmbH", "Software Developer", Location: "Example City", Url: "https://jobs.example.com/1"));
        var second = await CaptureAsync(new CaptureRequest("Sample Logistics AG", "Data Analyst"));
        await CaptureAsync(new CaptureRequest("Sample Logistics AG", "Team Lead", Application: new CaptureApplicationInput(ApplicationStatus.Applied)));

        var saved = await ListAsync();

        Assert.Equal([second.PostingId, first.PostingId], saved.Select(p => p.Id));
        var entry = saved[1];
        Assert.Equal(("Software Developer", "Example Software GmbH", first.CompanyId, "Example City", "https://jobs.example.com/1"),
            (entry.Title, entry.CompanyName, entry.CompanyId, entry.Location, entry.Url));
        Assert.Null(entry.ArchivedAt);
    }

    [Fact]
    public async Task Creating_an_application_removes_the_posting_from_the_list()
    {
        var saved = await CaptureAsync(new CaptureRequest("Example Software GmbH", "Software Developer"));

        var created = await Client.PostAsJsonAsync("/api/applications", new CreateApplicationInput(
            new ApplicationInput(), ApplicationStatus.Preparing, CompanyId: saved.CompanyId, JobPostingId: saved.PostingId), SignedInApi.Json, Ct);
        var application = await created.ReadAsync<ApplicationResponse>(Ct);

        Assert.Equal(saved.PostingId, application.Posting?.Id);
        Assert.Empty(await ListAsync());

        // an archived application still counts: the posting does not come back
        await Client.PostAsync($"/api/applications/{application.Id}/archive", null, Ct);
        Assert.Empty(await ListAsync());
    }

    [Fact]
    public async Task Archive_and_restore_a_posting()
    {
        var saved = await CaptureAsync(new CaptureRequest("Example Software GmbH", "Software Developer"));

        Assert.Equal(HttpStatusCode.NoContent, (await Client.PostAsync($"/api/postings/{saved.PostingId}/archive", null, Ct)).StatusCode);
        Assert.Empty(await ListAsync());
        var withArchived = await ListAsync("?includeArchived=true");
        Assert.NotNull(Assert.Single(withArchived).ArchivedAt);
        var posting = await (await Client.GetAsync($"/api/postings/{saved.PostingId}", Ct)).ReadAsync<JobPostingResponse>(Ct);
        Assert.NotNull(posting.ArchivedAt);

        Assert.Equal(HttpStatusCode.NoContent, (await Client.PostAsync($"/api/postings/{saved.PostingId}/restore", null, Ct)).StatusCode);
        Assert.Null(Assert.Single(await ListAsync()).ArchivedAt);
    }

    [Fact]
    public async Task Archiving_an_unknown_posting_is_not_found()
    {
        var response = await Client.PostAsync($"/api/postings/{Guid.NewGuid()}/archive", null, Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Saved_postings_require_sign_in()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.Anonymous.GetAsync("/api/postings/saved", Ct)).StatusCode);
    }

    private async Task<CaptureResult> CaptureAsync(CaptureRequest request) =>
        await (await Client.PostAsJsonAsync("/api/capture", request, SignedInApi.Json, Ct)).ReadAsync<CaptureResult>(Ct);

    private async Task<List<SavedPostingSummary>> ListAsync(string query = "") =>
        await (await Client.GetAsync($"/api/postings/saved{query}", Ct)).ReadAsync<List<SavedPostingSummary>>(Ct);
}
