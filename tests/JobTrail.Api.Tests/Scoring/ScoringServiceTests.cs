using System.Text.Json;
using JobTrail.Api.Tests.Ai;
using JobTrail.Api.Tests.Places;
using JobTrail.Application.Ai;
using JobTrail.Application.Budgets;
using JobTrail.Application.Scoring;
using JobTrail.Domain.Budgets;
using JobTrail.Domain.Companies;
using JobTrail.Domain.Postings;
using JobTrail.Domain.Search;
using JobTrail.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace JobTrail.Api.Tests.Scoring;

public sealed class ScoringServiceTests : IAsyncLifetime
{
    private const string Answer = """{"score":82,"reasoning":" Passt gut. ","gaps":"Kubernetes"}""";
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero));
    private AiTestDatabase _database = null!;
    private Guid _companyId;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _database = await AiTestDatabase.CreateAsync(Ct);
        await using var db = _database.CreateContext();
        db.SearchProfiles.Add(new SearchProfile(new SearchProfileDetails(["Backend Developer"], "Example City", 30, ["C#"], [], "Five years of .NET.")));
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
    public async Task Scores_the_newest_new_postings_within_the_daily_limit()
    {
        await AddPostingsAsync("Old", "Middle", "Newest");
        var provider = new FakeAiProvider((_, _) => Respond(Answer));

        var scored = await ScoreAsync(provider, dailyLimit: 2);

        Assert.Equal(2, scored);
        await using var db = _database.CreateContext();
        var postings = await db.JobPostings.OrderBy(p => p.CreatedAt).ToListAsync(Ct);
        Assert.Equal([null, 82, 82], postings.Select(p => p.Score));
        Assert.Equal(("Passt gut.", "Kubernetes"), (postings[2].ScoreReasoning, postings[2].ScoreGaps));
        var log = await db.AiCallLogs.FirstAsync(Ct);
        Assert.Equal(("scoring", nameof(JobPosting)), (log.Purpose, log.RelatedEntityType));
        Assert.Contains("Five years of .NET.", provider.Requests[0].Input);
        Assert.Contains("Title: Newest", provider.Requests[0].Input);
        Assert.Contains("Company: Muster GmbH", provider.Requests[0].Input);
        Assert.Equal((2, 2, 1), await StatusAsync(dailyLimit: 2));
    }

    [Theory]
    [InlineData(30, 35.4, "Distance: about 35 km from the search place, outside the radius of 30 km")]
    [InlineData(50, 35.4, "Distance: about 35 km from the search place, within the radius of 50 km")]
    [InlineData(null, 35.4, "Distance: about 35 km from the search place")]
    public void The_input_names_the_distance_and_the_radius(int? radius, double distance, string line)
    {
        var profile = new SearchProfile(new SearchProfileDetails(["Developer"], "Dortmund", radius, [], [], null));
        var posting = new JobPosting(_companyId, new JobPostingDetails("Developer", "Lüdenscheid"), _time.GetUtcNow(), PostingStatus.New);

        var input = PostingScoringPrompt.BuildInput(profile, posting, "Muster GmbH", distance);

        Assert.Contains("Place: Lüdenscheid\n" + line + "\n", input.ReplaceLineEndings("\n"));
    }

    [Fact]
    public void Without_a_known_distance_there_is_no_distance_line_but_the_place_rule_stays()
    {
        var profile = new SearchProfile(new SearchProfileDetails(["Developer"], "Dortmund", 30, [], [], null));
        var posting = new JobPosting(_companyId, new JobPostingDetails("Developer", "Bundesweit"), _time.GetUtcNow(), PostingStatus.New);

        Assert.DoesNotContain("Distance:", PostingScoringPrompt.BuildInput(profile, posting, "Muster GmbH"));
        Assert.Contains("outside the radius of the search profile and not fully remote, the score is at most 39", PostingScoringPrompt.Instructions.ReplaceLineEndings(" ").Replace("  ", " "));
    }

    [Fact]
    public async Task Scoring_sends_the_computed_distance()
    {
        await using (var db = _database.CreateContext())
        {
            (await db.SearchProfiles.SingleAsync(Ct)).Update(new SearchProfileDetails(["Developer"], "Dortmund", 30, [], [], null));
            db.JobPostings.Add(new JobPosting(_companyId, new JobPostingDetails("Far away", "Lüdenscheid"), _time.GetUtcNow(), PostingStatus.New));
            await db.SaveChangesAsync(Ct);
        }

        var provider = new FakeAiProvider((_, _) => Respond(Answer));
        await ScoreAsync(provider);

        Assert.Contains("Distance: about 35 km from the search place, outside the radius of 30 km", provider.Requests[0].Input);
    }

    [Fact]
    public async Task The_rest_waits_for_the_next_day()
    {
        await AddPostingsAsync("A", "B", "C");
        var provider = new FakeAiProvider((_, _) => Respond(Answer));

        await ScoreAsync(provider, dailyLimit: 2);
        Assert.Equal(0, await ScoreAsync(provider, dailyLimit: 2));

        _time.Advance(TimeSpan.FromDays(1));

        Assert.Equal(1, await ScoreAsync(provider, dailyLimit: 2));
        Assert.Equal(3, provider.Requests.Count);
    }

    [Fact]
    public async Task Score_more_and_a_raised_limit_hold_for_today_only()
    {
        await AddPostingsAsync("A", "B", "C", "D", "E");
        var provider = new FakeAiProvider((_, _) => Respond(Answer));
        await ScoreAsync(provider, dailyLimit: 1);

        await using (var db = _database.CreateContext())
        {
            var status = Scoring(await Budgets(db, provider, 1).AllowMoreAsync(AiBudgetKind.Scoring, new AllowMoreInput(2), Ct));
            Assert.Equal((3, 1, 1), (status.Limit, status.Used, status.DailyLimit));
        }

        Assert.Equal(2, await ScoreAsync(provider, dailyLimit: 1));

        await using (var db = _database.CreateContext())
        {
            await Budgets(db, provider, 1).SetTodayLimitAsync(AiBudgetKind.Scoring, new TodayLimitInput(4), Ct);
        }

        Assert.Equal(1, await ScoreAsync(provider, dailyLimit: 1));

        _time.Advance(TimeSpan.FromDays(1));

        Assert.Equal((1, 0, 1), await StatusAsync(dailyLimit: 1));
        Assert.Equal(1, await ScoreAsync(provider, dailyLimit: 1));
    }

    [Fact]
    public async Task Without_ai_postings_stay_unscored_and_nothing_fails()
    {
        await AddPostingsAsync("A");
        var provider = new FakeAiProvider { IsConfigured = false };

        Assert.Equal(0, await ScoreAsync(provider));

        Assert.Empty(provider.Requests);
        await using var db = _database.CreateContext();
        var response = await Budgets(db, provider).GetAsync(Ct);
        Assert.Equal((false, 1, 0), (response.AiAvailable, Scoring(response).Waiting, Scoring(response).Used));
    }

    [Fact]
    public async Task Only_unscored_new_postings_are_scored()
    {
        await AddPostingsAsync("New", "Interesting", "Dismissed", "Scored");
        await using (var db = _database.CreateContext())
        {
            var postings = await db.JobPostings.ToDictionaryAsync(p => p.Title, Ct);
            postings["Interesting"].ChangeStatus(PostingStatus.Interesting);
            postings["Dismissed"].ChangeStatus(PostingStatus.Dismissed);
            postings["Scored"].SetScore(10, null, null, _time.GetUtcNow());
            await db.SaveChangesAsync(Ct);
        }

        var provider = new FakeAiProvider((_, _) => Respond(Answer));

        Assert.Equal(1, await ScoreAsync(provider));
        Assert.Contains("Title: New", Assert.Single(provider.Requests).Input);
    }

    [Fact]
    public async Task Pending_postings_wait_for_the_research_while_research_is_left_today()
    {
        await AddPostingsAsync("Complete");
        await AddPostingsAsync(pending: true, "Short");
        var provider = new FakeAiProvider((_, _) => Respond(Answer));

        Assert.Equal(1, await ScoreAsync(provider));

        Assert.Contains("Title: Complete", Assert.Single(provider.Requests).Input);
        Assert.Equal(1, (await StatusAsync()).Waiting);
    }

    [Fact]
    public async Task Pending_postings_are_scored_when_no_research_is_left_today()
    {
        await AddPostingsAsync(pending: true, "Short");
        var provider = new FakeAiProvider((_, _) => Respond(Answer));

        Assert.Equal(1, await ScoreAsync(provider, researchLimit: 0));

        Assert.Contains("Data: only a short text from the source; not researched yet", provider.Requests[0].Input);
        await using var db = _database.CreateContext();
        Assert.Equal(PostingDataState.Pending, (await db.JobPostings.SingleAsync(Ct)).DataState);
    }

    [Fact]
    public async Task Pending_postings_are_scored_after_waiting_a_day()
    {
        await AddPostingsAsync(pending: true, "Short");
        var provider = new FakeAiProvider((_, _) => Respond(Answer));
        Assert.Equal(0, await ScoreAsync(provider));

        _time.Advance(ScoringService.MaxResearchWait);

        Assert.Equal(1, await ScoreAsync(provider));
    }

    [Fact]
    public async Task A_researched_new_posting_is_scored_again_with_its_data_state()
    {
        await AddPostingsAsync(pending: true, "Short");
        var provider = new FakeAiProvider((_, _) => Respond(Answer));
        await ScoreAsync(provider, researchLimit: 0);
        await using (var db = _database.CreateContext())
        {
            var posting = await db.JobPostings.SingleAsync(Ct);
            posting.RecordResearch(PostingDataState.Contradictory, "Der Text beschreibt eine andere Stelle.", _time.GetUtcNow());
            await db.SaveChangesAsync(Ct);
        }

        Assert.Equal(1, await ScoreAsync(provider));

        Assert.Contains("Data: contradictory information (Der Text beschreibt eine andere Stelle.)", provider.Requests[1].Input);
    }

    [Fact]
    public async Task A_failed_call_counts_and_stops_the_run()
    {
        await AddPostingsAsync("A", "B");
        var provider = new FakeAiProvider((_, _) => Respond("""{"score":140,"reasoning":"x","gaps":null}"""));

        Assert.Equal(0, await ScoreAsync(provider));

        Assert.Single(provider.Requests);
        Assert.Equal((50, 1, 2), await StatusAsync());
    }

    [Theory]
    [InlineData("""{"score":0,"reasoning":"Passt nicht.","gaps":null}""", 0)]
    [InlineData("""{"score":100,"reasoning":"Passt.","gaps":" "}""", 100)]
    public void Parses_scores_at_the_edges(string json, int score)
    {
        var (value, reasoning, gaps) = ScoringService.Parse(JsonDocument.Parse(json).RootElement);

        Assert.Equal(score, value);
        Assert.NotNull(reasoning);
        Assert.Null(gaps);
    }

    [Theory]
    [InlineData("""{"score":-1,"reasoning":"x","gaps":null}""")]
    [InlineData("""{"score":"high","reasoning":"x","gaps":null}""")]
    [InlineData("""{"reasoning":"x","gaps":null}""")]
    public void Rejects_invalid_answers(string json)
    {
        var error = Assert.Throws<AiException>(() => ScoringService.Parse(JsonDocument.Parse(json).RootElement));

        Assert.Equal(AiErrorCodes.InvalidResponse, error.Code);
    }

    private static Task<AiProviderResponse> Respond(string json) => Task.FromResult(new AiProviderResponse(json, "fake-model", 100, 20, 0.001m));

    private Task AddPostingsAsync(params string[] titles) => AddPostingsAsync(false, titles);

    private async Task AddPostingsAsync(bool pending, params string[] titles)
    {
        await using var db = _database.CreateContext();
        foreach (var title in titles)
        {
            var posting = new JobPosting(_companyId, new JobPostingDetails(title, Description: $"About {title}"), _time.GetUtcNow(), PostingStatus.New);
            if (pending)
            {
                posting.MarkForResearch();
            }

            db.JobPostings.Add(posting);
            _time.Advance(TimeSpan.FromMinutes(1));
        }

        await db.SaveChangesAsync(Ct);
    }

    private async Task<int> ScoreAsync(FakeAiProvider provider, int dailyLimit = 50, int researchLimit = 20)
    {
        await using var db = _database.CreateContext();
        return await Service(db, provider, dailyLimit, researchLimit).ScoreDueAsync(Ct);
    }

    private async Task<(int Limit, int Used, int Waiting)> StatusAsync(int dailyLimit = 50)
    {
        await using var db = _database.CreateContext();
        var status = Scoring(await Budgets(db, new FakeAiProvider(), dailyLimit).GetAsync(Ct));
        return (status.Limit, status.Used, status.Waiting);
    }

    private static AiBudgetStatus Scoring(AiBudgetsResponse response) => response.Budgets.Single(b => b.Kind == AiBudgetKind.Scoring);

    private AiBudgetService Budgets(JobTrailDbContext db, IAiProvider provider, int dailyLimit = 50, int researchLimit = 20) =>
        new(
            db,
            new AiClient(provider, db, _time, NullLogger<AiClient>.Instance),
            Options.Create(new AiBudgetOptions { Scoring = dailyLimit, Research = researchLimit }),
            _time);

    private ScoringService Service(JobTrailDbContext db, IAiProvider provider, int dailyLimit = 50, int researchLimit = 20)
    {
        var ai = new AiClient(provider, db, _time, NullLogger<AiClient>.Instance);
        return new(db, ai, Budgets(db, provider, dailyLimit, researchLimit), TestPlaces.Service, _time, NullLogger<ScoringService>.Instance);
    }
}
