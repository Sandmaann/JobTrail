using System.Net;
using System.Net.Http.Json;
using JobTrail.Api.Tests.Infrastructure;
using JobTrail.Application.Postings;
using JobTrail.Domain.Companies;
using JobTrail.Domain.Postings;
using JobTrail.Domain.Search;
using JobTrail.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace JobTrail.Api.Tests.Postings;

public sealed class InboxEndpointTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Start = new(2026, 12, 14, 7, 0, 0, TimeSpan.Zero);
    private SignedInApi _api = null!;
    private Guid _companyId;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _api = await SignedInApi.StartAsync(Ct);
        await WithDbAsync(db =>
        {
            var company = new Company("Muster GmbH", CompanyKind.Employer);
            db.Companies.Add(company);
            _companyId = company.Id;
            Add(db, "Unscored old", 0, "Bundesagentur");
            Add(db, "Unscored new", 1, "Adzuna").AddSighting("Bundesagentur", null, Start);
            Add(db, "Good", 2, "Adzuna").SetScore(90, "Passt.", "Englisch", Start);
            Add(db, "Fair", 3, "Bundesagentur").SetScore(55, "Teilweise.", null, Start);
            Add(db, "Kept", 4, "Bundesagentur", PostingStatus.Interesting);
            Add(db, "Praktikum", 5, "Adzuna").DismissByFilter(new PostingFilter(FilterReason.ExcludedWord, "Praktikum"));
            Add(db, "Researched", 6, "Bundesagentur", PostingStatus.Interesting)
                .RecordResearch(PostingDataState.Contradictory, "Anderer Ort auf der Karriereseite.", Start);
        });
    }

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task New_postings_come_best_score_first_and_unscored_last()
    {
        var inbox = await InboxAsync("/api/postings/inbox");

        Assert.Equal(["Good", "Fair", "Unscored new", "Unscored old"], inbox.Select(p => p.Title));
        Assert.Equal(new PostingScore(90, "Passt.", "Englisch", Start), inbox[0].Score);
        Assert.Equal(("Muster GmbH", "https://jobs.example.com/Good"), (inbox[0].CompanyName, inbox[0].Url));
        Assert.Equal(["Bundesagentur", "Adzuna"], inbox[2].Sources);
    }

    [Fact]
    public async Task Filters_by_source_and_shows_dismissed_with_the_reason()
    {
        var adzuna = await InboxAsync("/api/postings/inbox?source=Adzuna");
        var dismissed = await InboxAsync("/api/postings/inbox?dismissed=true");

        Assert.Equal(["Good", "Unscored new"], adzuna.Select(p => p.Title));
        var praktikum = Assert.Single(dismissed);
        Assert.Equal((PostingStatus.Dismissed, new PostingFilter(FilterReason.ExcludedWord, "Praktikum")), (praktikum.Status, praktikum.Filter));
    }

    [Fact]
    public async Task Postings_show_state_distance_and_remote_share()
    {
        await WithDbAsync(db =>
        {
            db.SearchProfiles.Add(new SearchProfile(new SearchProfileDetails(["Developer"], "Dortmund", 30, [], [], null)));
            db.JobPostings.Add(new JobPosting(_companyId, new JobPostingDetails("Placed", "Lüdenscheid", "Hybrid"), Start, PostingStatus.New));
        });

        var inbox = await InboxAsync("/api/postings/inbox");

        var placed = inbox.Single(p => p.Title == "Placed");
        Assert.Equal(("NRW", "Hybrid"), (placed.State, placed.Remote));
        Assert.InRange(placed.DistanceKm!.Value, 30, 40);
        var unknown = inbox.Single(p => p.Title == "Good");
        Assert.Equal((null, null, null), (unknown.State, unknown.DistanceKm, unknown.Remote));
    }

    [Fact]
    public async Task Counts_new_postings()
    {
        var count = await _api.Client.GetFromJsonAsync<InboxCount>("/api/postings/inbox/count", SignedInApi.Json, Ct);

        Assert.Equal(4, count!.New);
    }

    [Fact]
    public async Task An_application_for_an_inbox_posting_marks_it_interesting()
    {
        var posting = (await InboxAsync("/api/postings/inbox"))[0];

        var response = await _api.Client.PostAsJsonAsync("/api/applications", new
        {
            status = "Preparing",
            companyId = posting.CompanyId,
            jobPostingId = posting.Id,
            details = new { },
        }, Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.DoesNotContain(await InboxAsync("/api/postings/inbox"), p => p.Id == posting.Id);
    }

    [Fact]
    public async Task Inbox_requires_sign_in()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.Anonymous.GetAsync("/api/postings/inbox", Ct)).StatusCode);
    }

    [Fact]
    public async Task Postings_show_their_data_state()
    {
        var inbox = await InboxAsync("/api/postings/inbox");
        Assert.All(inbox, p => Assert.Equal(new PostingData(PostingDataState.NotRequired, null, null), p.Data));

        var researched = WithDb(db => db.JobPostings.Single(p => p.Title == "Researched").Id);
        var posting = await _api.Client.GetFromJsonAsync<JobPostingResponse>($"/api/postings/{researched}", SignedInApi.Json, Ct);

        Assert.Equal(new PostingData(PostingDataState.Contradictory, "Anderer Ort auf der Karriereseite.", Start), posting!.Data);
    }

    [Fact]
    public async Task Research_now_needs_ai_and_research_left_today()
    {
        var id = WithDb(db => db.JobPostings.Single(p => p.Title == "Good").Id);

        var withoutAi = await _api.Client.PostAsync($"/api/postings/{id}/research", null, Ct);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, withoutAi.StatusCode);

        (await _api.Client.PutAsJsonAsync("/api/ai-budgets/Research/today-limit", new { limit = 0 }, Ct)).EnsureSuccessStatusCode();
        var usedUp = await _api.Client.PostAsync($"/api/postings/{id}/research", null, Ct);
        Assert.Equal(HttpStatusCode.Conflict, usedUp.StatusCode);
        Assert.Contains("budget_exhausted", await usedUp.Content.ReadAsStringAsync(Ct));

        var unknown = await _api.Client.PostAsync($"/api/postings/{Guid.NewGuid()}/research", null, Ct);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Fact]
    public async Task Salary_estimate_needs_ai_and_a_known_posting()
    {
        var id = WithDb(db => db.JobPostings.Single(p => p.Title == "Good").Id);

        var withoutAi = await _api.Client.PostAsync($"/api/postings/{id}/salary-estimate", null, Ct);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, withoutAi.StatusCode);

        var unknown = await _api.Client.PostAsync($"/api/postings/{Guid.NewGuid()}/salary-estimate", null, Ct);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    private JobPosting Add(JobTrailDbContext db, string title, int minutes, string source, PostingStatus status = PostingStatus.New)
    {
        var posting = new JobPosting(_companyId, new JobPostingDetails(title, "Example City"), Start.AddMinutes(minutes), status);
        posting.AddSighting(source, $"https://jobs.example.com/{title}", Start.AddMinutes(minutes), externalId: title);
        db.JobPostings.Add(posting);
        return posting;
    }

    private async Task<List<InboxPosting>> InboxAsync(string url) =>
        (await _api.Client.GetFromJsonAsync<List<InboxPosting>>(url, SignedInApi.Json, Ct))!;

    private T WithDb<T>(Func<JobTrailDbContext, T> read)
    {
        using var scope = _api.Factory.Services.CreateScope();
        return read(scope.ServiceProvider.GetRequiredService<JobTrailDbContext>());
    }

    private async Task WithDbAsync(Action<JobTrailDbContext> change)
    {
        using var scope = _api.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JobTrailDbContext>();
        change(db);
        await db.SaveChangesAsync(Ct);
    }
}
