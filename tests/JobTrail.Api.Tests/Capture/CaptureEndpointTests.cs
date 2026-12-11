using System.Net;
using System.Net.Http.Json;
using JobTrail.Api.Tests.Ai;
using JobTrail.Api.Tests.Infrastructure;
using JobTrail.Application.Ai;
using JobTrail.Application.Applications;
using JobTrail.Application.Capture;
using JobTrail.Application.Common;
using JobTrail.Application.Postings;
using JobTrail.Domain.Applications;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace JobTrail.Api.Tests.Capture;

public sealed class CaptureEndpointTests : IAsyncDisposable
{
    private const string Extraction = """
        {"isJobPosting":true,"company":"Example Software GmbH","title":"Software Developer","location":"Example City",
         "remote":"hybrid","salary":"60–70k","description":"Build things.","source":"Company website",
         "contact":{"name":"Erika Example","role":"Team lead","email":"erika@example.com","phone":null}}
        """;

    private const string JsonLdPage = """
        <html><head><title>Job</title><script type="application/ld+json">
        {"@type":"JobPosting","title":"Data Analyst","hiringOrganization":{"name":"Sample Logistics AG"},
         "jobLocation":{"address":{"addressLocality":"Sample Town"}},"description":"<p>Analyse data.</p>"}
        </script></head><body></body></html>
        """;

    private readonly TempDataDirectory _data = new();
    private ApiFactory? _factory;
    private HttpClient? _client;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private FakeAiProvider Ai { get; set; } = new((_, _) => Task.FromResult(new AiProviderResponse(Extraction, "fake-model", 1000, 300, 0.0003m)));

    private FakeFetcher Fetcher { get; } = new();

    [Fact]
    public async Task Preview_of_pasted_text_returns_the_ai_draft()
    {
        var client = await StartAsync();

        var preview = await (await client.PostAsJsonAsync("/api/capture/preview", new { text = "Posting text", url = "https://jobs.example.com/1" }, Ct))
            .ReadAsync<CapturePreview>(Ct);

        Assert.Equal(
            new CaptureDraft("Example Software GmbH", "Software Developer", "Example City", "hybrid", "60–70k", "Build things.",
                new ContactSuggestion("Erika Example", "Team lead", "erika@example.com", null), "Company website", "https://jobs.example.com/1"),
            preview.Draft);
        Assert.True(preview.AiUsed);
        Assert.NotNull(preview.AiLogId);
        Assert.Null(preview.ExistingCompany);
        Assert.Null(preview.ExistingPosting);
        Assert.Null(Fetcher.Requested); // with text, the link is not loaded
    }

    [Fact]
    public async Task Preview_reports_known_company_and_posting()
    {
        var client = await StartAsync();
        var saved = await SaveAsync(client, new CaptureRequest("Example Software AG", "Software Developer", Url: "https://jobs.example.com/1"));

        var byUrl = await PreviewAsync(client, new { text = "Posting text", url = "https://jobs.example.com/1/" });
        var byTitle = await PreviewAsync(client, new { text = "Posting text", url = "https://other.example.com/x" });

        Assert.Equal(new KnownCompany(saved.CompanyId, "Example Software AG"), byUrl.ExistingCompany);
        Assert.Equal(saved.PostingId, byUrl.ExistingPosting?.Id);
        Assert.Equal(saved.PostingId, byTitle.ExistingPosting?.Id);
        Assert.Empty(byTitle.ExistingPosting!.ApplicationIds);
    }

    [Fact]
    public async Task Known_check_finds_the_posting_by_link_without_ai()
    {
        var client = await StartAsync();
        var saved = await SaveAsync(client, new CaptureRequest("Example Software AG", "Software Developer", Url: "https://Jobs.example.com/1?id=7&utm_source=mail"));

        var known = await KnownAsync(client, "https://jobs.example.com/1/?utm_campaign=x&id=7#apply");
        var other = await KnownAsync(client, "https://jobs.example.com/1?id=8");

        Assert.Equal(new KnownCompany(saved.CompanyId, "Example Software AG"), known.Company);
        Assert.Equal((saved.PostingId, "Software Developer"), (known.Posting?.Id, known.Posting?.Title));
        Assert.Equal(new CaptureKnownResult(null, null), other);
        Assert.Empty(Ai.Requests);
    }

    [Fact]
    public async Task Known_check_rejects_invalid_links()
    {
        var client = await StartAsync();

        var response = await client.GetAsync("/api/capture/known?url=" + Uri.EscapeDataString("ftp://example.com/x"), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Preview_of_a_link_without_ai_uses_the_structured_data()
    {
        Ai = new FakeAiProvider { IsConfigured = false };
        Fetcher.Html = JsonLdPage;
        var client = await StartAsync();

        var preview = await PreviewAsync(client, new { url = "https://careers.example.com/jobs/7" });

        Assert.Equal(new Uri("https://careers.example.com/jobs/7"), Fetcher.Requested);
        Assert.False(preview.AiUsed);
        Assert.Null(preview.AiLogId);
        Assert.Equal(
            new CaptureDraft("Sample Logistics AG", "Data Analyst", "Sample Town", null, null, "Analyse data.", null, null, "https://careers.example.com/jobs/7"),
            preview.Draft);
    }

    [Fact]
    public async Task Preview_of_a_link_without_ai_and_without_structured_data_is_unavailable()
    {
        Ai = new FakeAiProvider { IsConfigured = false };
        Fetcher.Html = $"<main><p>{new string('x', 300)}</p></main>";
        var client = await StartAsync();

        var response = await client.PostAsJsonAsync("/api/capture/preview", new { url = "https://careers.example.com/jobs/7" }, Ct);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(AiErrorCodes.Unavailable, await response.ProblemCodeAsync(Ct));
    }

    [Theory]
    [InlineData(LinkErrorCodes.FetchFailed)]
    [InlineData(LinkErrorCodes.NotAllowed)]
    public async Task Link_that_cannot_be_loaded_asks_for_text(string code)
    {
        Fetcher.Error = new UnprocessableException(code, "Nope.");
        var client = await StartAsync();

        var response = await client.PostAsJsonAsync("/api/capture/preview", new { url = "https://portal.example.com/job/1" }, Ct);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(code, await response.ProblemCodeAsync(Ct));
    }

    [Fact]
    public async Task Text_without_posting_is_reported()
    {
        Ai = new FakeAiProvider((_, _) => Task.FromResult(new AiProviderResponse(
            """{"isJobPosting":false,"company":null,"title":null,"location":null,"remote":null,"salary":null,"description":null,"contact":null,"source":null}""",
            "fake-model", 10, 10, null)));
        var client = await StartAsync();

        var response = await client.PostAsJsonAsync("/api/capture/preview", new { text = "Hello world" }, Ct);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(CaptureErrorCodes.NotAPosting, await response.ProblemCodeAsync(Ct));
    }

    [Fact]
    public async Task Preview_needs_a_link_or_text()
    {
        var client = await StartAsync();

        var response = await client.PostAsJsonAsync("/api/capture/preview", new { text = " " }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Save_creates_company_posting_with_sighting_and_application()
    {
        Ai = new FakeAiProvider { IsConfigured = false }; // saving works without AI
        var client = await StartAsync();

        var result = await SaveAsync(client, new CaptureRequest(
            "Example Software GmbH", "Software Developer", "Example City", "hybrid", "60–70k", "Build things.", "Company website", "https://jobs.example.com/1",
            Application: new CaptureApplicationInput(ApplicationStatus.Preparing, NextStep: "Write cover letter", NextStepDue: new DateOnly(2026, 12, 20), Interest: 4)));

        Assert.True(result.CompanyCreated);
        Assert.True(result.PostingCreated);
        var posting = await (await client.GetAsync($"/api/postings/{result.PostingId}", Ct)).ReadAsync<JobPostingResponse>(Ct);
        Assert.Equal(("Software Developer", "Example City", "Build things."), (posting.Title, posting.Location, posting.Description));
        var sighting = Assert.Single(posting.Sightings);
        Assert.Equal(("Company website", "https://jobs.example.com/1"), (sighting.Source, sighting.Url));
        var application = await (await client.GetAsync($"/api/applications/{result.ApplicationId}", Ct)).ReadAsync<ApplicationResponse>(Ct);
        Assert.Equal(ApplicationStatus.Preparing, application.Status);
        Assert.Equal(result.PostingId, application.Posting?.Id);
        Assert.Equal(("Write cover letter", new DateOnly(2026, 12, 20), 4), (application.NextStep, application.NextStepDue, application.Interest));
        Assert.Equal("Company website", application.Source);
    }

    [Fact]
    public async Task Saving_links_the_ai_log_entry_to_the_posting()
    {
        var client = await StartAsync();
        var preview = await PreviewAsync(client, new { text = "Posting text" });

        var saved = await SaveAsync(client, new CaptureRequest("Example Software GmbH", "Software Developer", AiLogId: preview.AiLogId));

        var entry = await (await client.GetAsync($"/api/ai/log/{preview.AiLogId}", Ct)).ReadAsync<AiLogEntry>(Ct);
        Assert.Equal(("JobPosting", saved.PostingId), (entry.RelatedEntityType, entry.RelatedEntityId));
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(
            "/api/capture", new CaptureRequest("Example Software GmbH", "Other", AiLogId: Guid.NewGuid()), SignedInApi.Json, Ct)).StatusCode);
    }

    [Fact]
    public async Task Saving_a_known_posting_adds_a_sighting_instead_of_a_duplicate()
    {
        var client = await StartAsync();
        var first = await SaveAsync(client, new CaptureRequest("Example Software GmbH", "Software Developer", Source: "LinkedIn", Url: "https://linkedin.example.com/1"));

        var second = await SaveAsync(client, new CaptureRequest("example software", "software developer", Source: "Company website", Url: "https://jobs.example.com/1"));
        var third = await SaveAsync(client, new CaptureRequest("Other Name", "Other title", CompanyId: first.CompanyId, ExistingPostingId: first.PostingId));

        Assert.Equal((first.CompanyId, false, first.PostingId, false), (second.CompanyId, second.CompanyCreated, second.PostingId, second.PostingCreated));
        Assert.Equal(first.PostingId, third.PostingId);
        Assert.Null(second.ApplicationId);
        var posting = await (await client.GetAsync($"/api/postings/{first.PostingId}", Ct)).ReadAsync<JobPostingResponse>(Ct);
        Assert.Equal(["LinkedIn", "Company website", "Manual"], posting.Sightings.Select(s => s.Source));
        Assert.Equal("Software Developer", posting.Title);
    }

    [Fact]
    public async Task Existing_posting_of_another_company_is_rejected()
    {
        var client = await StartAsync();
        var first = await SaveAsync(client, new CaptureRequest("Example Software GmbH", "Software Developer"));
        var other = await SaveAsync(client, new CaptureRequest("Sample Logistics AG", "Data Analyst"));

        var response = await client.PostAsJsonAsync(
            "/api/capture", new CaptureRequest("x", "y", CompanyId: other.CompanyId, ExistingPostingId: first.PostingId), SignedInApi.Json, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Capture_requires_sign_in()
    {
        await StartAsync();
        using var anonymous = _factory!.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync("/api/capture/preview", new { text = "x" }, Ct)).StatusCode);
    }

    public async ValueTask DisposeAsync()
    {
        _client?.Dispose();
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }

        _data.Dispose();
    }

    private async Task<HttpClient> StartAsync()
    {
        var ai = Ai;
        _factory = new ApiFactory(_data.Path, builder => builder.ConfigureTestServices(services =>
        {
            services.AddScoped<IAiProvider>(_ => ai);
            services.AddScoped<IWebPageFetcher>(_ => Fetcher);
        }));
        _client = _factory.CreateClient();
        var response = await _client.PostAsJsonAsync("/api/setup/", new { email = "alex@example.org", password = "correct horse battery" }, Ct);
        response.EnsureSuccessStatusCode();
        return _client;
    }

    private static async Task<CapturePreview> PreviewAsync(HttpClient client, object request) =>
        await (await client.PostAsJsonAsync("/api/capture/preview", request, Ct)).ReadAsync<CapturePreview>(Ct);

    private static async Task<CaptureKnownResult> KnownAsync(HttpClient client, string url) =>
        await (await client.GetAsync("/api/capture/known?url=" + Uri.EscapeDataString(url), Ct)).ReadAsync<CaptureKnownResult>(Ct);

    private static async Task<CaptureResult> SaveAsync(HttpClient client, CaptureRequest request) =>
        await (await client.PostAsJsonAsync("/api/capture", request, SignedInApi.Json, Ct)).ReadAsync<CaptureResult>(Ct);

    private sealed class FakeFetcher : IWebPageFetcher
    {
        public string Html { get; set; } = "<html></html>";

        public UnprocessableException? Error { get; set; }

        public Uri? Requested { get; private set; }

        public Task<FetchedPage> FetchAsync(Uri url, CancellationToken cancellationToken)
        {
            Requested = url;
            return Error is null ? Task.FromResult(new FetchedPage(url, Html)) : throw Error;
        }
    }
}
