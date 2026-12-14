using System.Text.Json;
using JobTrail.Api.Tests.Ai;
using JobTrail.Application.Ai;
using JobTrail.Application.Budgets;
using JobTrail.Application.Common;
using JobTrail.Application.Research;
using JobTrail.Domain.Budgets;
using JobTrail.Domain.Companies;
using JobTrail.Domain.Postings;
using JobTrail.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace JobTrail.Api.Tests.Research;

public sealed class PostingResearchServiceTests : IAsyncLifetime
{
    private const string Found = """
        {"state":"found","url":"https://karriere.muster.example/jobs/42","description":"Wir suchen ...\n- C#\n- SQL",
         "remote":"2 Tage Homeoffice","salary":null,"note":"Auf der Karriereseite gefunden."}
        """;

    private const string NotFound = """
        {"state":"not_found","url":null,"description":null,"remote":null,"salary":null,"note":"Kein Original gefunden; Angaben plausibel."}
        """;

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero));
    private AiTestDatabase _database = null!;
    private Guid _companyId;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _database = await AiTestDatabase.CreateAsync(Ct);
        await using var db = _database.CreateContext();
        var company = new Company("Muster GmbH", CompanyKind.Employer);
        db.Companies.Add(company);
        _companyId = company.Id;
        await db.SaveChangesAsync(Ct);
    }

    public ValueTask DisposeAsync()
    {
        _database.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Researches_the_newest_pending_postings_within_the_daily_limit()
    {
        await AddAsync("Old");
        await AddAsync("Middle");
        await AddAsync("Newest");
        var provider = new FakeAiProvider((_, _) => Respond(NotFound));

        Assert.Equal(2, await ResearchDueAsync(provider, dailyLimit: 2));

        await using var db = _database.CreateContext();
        var postings = await db.JobPostings.OrderBy(p => p.CreatedAt).ToListAsync(Ct);
        Assert.Equal([PostingDataState.Pending, PostingDataState.NotFound, PostingDataState.NotFound], postings.Select(p => p.DataState));
        Assert.Equal("Kein Original gefunden; Angaben plausibel.", postings[2].DataNote);
        Assert.Equal(_time.GetUtcNow(), postings[2].ResearchedAt);
        Assert.Contains("Title: Newest", provider.Requests[0].Input);
        Assert.Contains("Company: Muster GmbH", provider.Requests[0].Input);
        Assert.Contains("E-Mail: Indeed: https://de.indeed.com/viewjob?jk=Newest", provider.Requests[0].Input);
        var log = await db.AiCallLogs.FirstAsync(Ct);
        Assert.Equal(("research", nameof(JobPosting)), (log.Purpose, log.RelatedEntityType));
        Assert.Equal((2, 2, 1), await StatusAsync(dailyLimit: 2));
    }

    [Fact]
    public async Task Sends_a_web_search_with_the_blocked_job_portals()
    {
        await AddAsync("Developer");
        var provider = new FakeAiProvider((_, _) => Respond(NotFound));

        await ResearchDueAsync(provider, options: new ResearchOptions { MaxSearches = 3 });

        var search = Assert.Single(provider.Requests).WebSearch;
        Assert.NotNull(search);
        Assert.Equal(3, search.MaxSearches);
        Assert.Contains("indeed.com", search.BlockedDomains);
        Assert.Contains("stepstone.de", search.BlockedDomains);
        Assert.Contains("arbeitsagentur.de", search.BlockedDomains);
    }

    [Fact]
    public async Task Configured_blocklist_replaces_the_default()
    {
        await AddAsync("Developer");
        var provider = new FakeAiProvider((_, _) => Respond(NotFound));

        await ResearchDueAsync(provider, options: new ResearchOptions { BlockedDomains = [" Portal.Example ", "", "portal.example"] });

        Assert.Equal(["portal.example"], provider.Requests[0].WebSearch!.BlockedDomains);
    }

    [Fact]
    public async Task Skips_dismissed_and_complete_postings()
    {
        await AddAsync("Dismissed", status: PostingStatus.Dismissed);
        await AddAsync("Complete", pending: false);
        var provider = new FakeAiProvider((_, _) => Respond(NotFound));

        Assert.Equal(0, await ResearchDueAsync(provider));

        Assert.Empty(provider.Requests);
        Assert.Equal(0, (await StatusAsync()).Waiting);
    }

    [Fact]
    public async Task Found_original_replaces_the_description_and_is_added_as_a_sighting()
    {
        var id = await AddAsync("Developer", salary: "50k");
        var provider = new FakeAiProvider((_, _) => Respond(Found));

        await ResearchDueAsync(provider);

        await using var db = _database.CreateContext();
        var posting = await db.JobPostings.SingleAsync(p => p.Id == id, Ct);
        Assert.Equal(PostingDataState.Found, posting.DataState);
        Assert.Equal("Wir suchen ...\n- C#\n- SQL", posting.Description);
        Assert.Equal(("2 Tage Homeoffice", "50k"), (posting.Remote, posting.Salary));
        var sighting = Assert.Single(posting.Sightings, s => s.Source == PostingResearchService.SightingSource);
        Assert.Equal("https://karriere.muster.example/jobs/42", sighting.Url);
    }

    [Theory]
    [InlineData("https://de.indeed.com/viewjob?jk=1")]
    [InlineData("not a link")]
    [InlineData(null)]
    public async Task Found_page_on_a_job_portal_or_without_link_counts_as_not_found(string? url)
    {
        var id = await AddAsync("Developer");
        var answer = JsonSerializer.Serialize(new
        {
            state = "found",
            url,
            description = "Volltext",
            remote = (string?)null,
            salary = (string?)null,
            note = "Gefunden.",
        });
        var provider = new FakeAiProvider((_, _) => Respond(answer));

        await ResearchDueAsync(provider);

        await using var db = _database.CreateContext();
        var posting = await db.JobPostings.SingleAsync(p => p.Id == id, Ct);
        Assert.Equal(PostingDataState.NotFound, posting.DataState);
        Assert.Equal("Gefunden. Die gefundene Seite war nicht verwendbar.", posting.DataNote);
        Assert.Equal("About Developer", posting.Description);
        Assert.Single(posting.Sightings);
    }

    [Fact]
    public async Task Contradictory_information_is_recorded_with_the_note()
    {
        var id = await AddAsync("Developer");
        var provider = new FakeAiProvider((_, _) => Respond("""
            {"state":"Contradictory","url":null,"description":null,"remote":null,"salary":null,"note":"Der Text beschreibt eine Lagerstelle."}
            """));

        await ResearchDueAsync(provider);

        await using var db = _database.CreateContext();
        var posting = await db.JobPostings.SingleAsync(p => p.Id == id, Ct);
        Assert.Equal((PostingDataState.Contradictory, "Der Text beschreibt eine Lagerstelle."), (posting.DataState, posting.DataNote));
    }

    [Fact]
    public async Task A_failed_call_counts_and_stops_the_run()
    {
        await AddAsync("A");
        await AddAsync("B");
        var provider = new FakeAiProvider((_, _) => Respond("""{"state":"maybe","url":null,"description":null,"remote":null,"salary":null,"note":""}"""));

        Assert.Equal(0, await ResearchDueAsync(provider));

        Assert.Single(provider.Requests);
        Assert.Equal((20, 1, 2), await StatusAsync());
    }

    [Fact]
    public async Task Without_ai_nothing_is_researched()
    {
        await AddAsync("A");
        var provider = new FakeAiProvider { IsConfigured = false };

        Assert.Equal(0, await ResearchDueAsync(provider));
    }

    [Fact]
    public async Task Research_now_works_for_any_posting_and_counts_against_the_limit()
    {
        var id = await AddAsync("Developer", pending: false, status: PostingStatus.Interesting);
        var provider = new FakeAiProvider((_, _) => Respond(Found));

        await using var db = _database.CreateContext();
        var response = await Service(db, provider).ResearchNowAsync(id, Ct);

        Assert.Equal(PostingDataState.Found, response.Data.State);
        Assert.Equal("Auf der Karriereseite gefunden.", response.Data.Note);
        Assert.Contains(response.Sightings, s => s.Url == "https://karriere.muster.example/jobs/42");
        Assert.Equal(1, (await StatusAsync()).Used);
    }

    [Fact]
    public async Task Research_now_is_refused_when_todays_limit_is_used_up()
    {
        var id = await AddAsync("Developer");
        var provider = new FakeAiProvider((_, _) => Respond(NotFound));

        await using var db = _database.CreateContext();
        var error = await Assert.ThrowsAsync<ConflictException>(() => Service(db, provider, dailyLimit: 0).ResearchNowAsync(id, Ct));

        Assert.Equal(ConflictCodes.BudgetExhausted, error.Code);
        Assert.Empty(provider.Requests);
    }

    [Fact]
    public async Task Research_now_counts_a_failed_call()
    {
        var id = await AddAsync("Developer");
        var provider = new FakeAiProvider((_, _) => Task.FromException<AiProviderResponse>(new AiException(AiErrorCodes.Timeout, "Too slow.")));

        await using (var db = _database.CreateContext())
        {
            var error = await Assert.ThrowsAsync<AiException>(() => Service(db, provider).ResearchNowAsync(id, Ct));
            Assert.Equal(AiErrorCodes.Timeout, error.Code);
        }

        Assert.Equal(1, (await StatusAsync()).Used);
    }

    [Fact]
    public async Task Research_now_of_an_unknown_posting_is_not_found()
    {
        await using var db = _database.CreateContext();

        await Assert.ThrowsAsync<NotFoundException>(() => Service(db, new FakeAiProvider()).ResearchNowAsync(Guid.NewGuid(), Ct));
    }

    [Fact]
    public void Blocked_domains_cover_subdomains_only_at_label_boundaries()
    {
        var options = new ResearchOptions { BlockedDomains = ["indeed.com"] };

        Assert.True(options.IsBlocked(new Uri("https://indeed.com/x")));
        Assert.True(options.IsBlocked(new Uri("https://de.INDEED.com/x")));
        Assert.False(options.IsBlocked(new Uri("https://notindeed.com/x")));
    }

    private static Task<AiProviderResponse> Respond(string json) => Task.FromResult(new AiProviderResponse(json, "fake-model", 100, 20, 0.001m));

    private async Task<Guid> AddAsync(string title, bool pending = true, PostingStatus status = PostingStatus.New, string? salary = null)
    {
        await using var db = _database.CreateContext();
        var posting = new JobPosting(_companyId, new JobPostingDetails(title, Salary: salary, Description: $"About {title}"), _time.GetUtcNow(), status);
        posting.AddSighting("E-Mail: Indeed", $"https://de.indeed.com/viewjob?jk={title}", _time.GetUtcNow());
        if (pending)
        {
            posting.MarkForResearch();
        }

        db.JobPostings.Add(posting);
        await db.SaveChangesAsync(Ct);
        _time.Advance(TimeSpan.FromMinutes(1));
        return posting.Id;
    }

    private async Task<int> ResearchDueAsync(FakeAiProvider provider, int dailyLimit = 20, ResearchOptions? options = null)
    {
        await using var db = _database.CreateContext();
        return await Service(db, provider, dailyLimit, options).ResearchDueAsync(Ct);
    }

    private async Task<(int Limit, int Used, int Waiting)> StatusAsync(int dailyLimit = 20)
    {
        await using var db = _database.CreateContext();
        var status = (await Budgets(db, new FakeAiProvider(), dailyLimit).GetAsync(Ct)).Budgets.Single(b => b.Kind == AiBudgetKind.Research);
        return (status.Limit, status.Used, status.Waiting);
    }

    private AiBudgetService Budgets(JobTrailDbContext db, IAiProvider provider, int dailyLimit = 20) =>
        new(db, new AiClient(provider, db, _time, NullLogger<AiClient>.Instance), Options.Create(new AiBudgetOptions { Research = dailyLimit }), _time);

    private PostingResearchService Service(JobTrailDbContext db, IAiProvider provider, int dailyLimit = 20, ResearchOptions? options = null) =>
        new(
            db,
            new AiClient(provider, db, _time, NullLogger<AiClient>.Instance),
            Budgets(db, provider, dailyLimit),
            Options.Create(options ?? new ResearchOptions()),
            _time,
            NullLogger<PostingResearchService>.Instance);
}
