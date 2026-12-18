using JobTrail.Api.Tests.Ai;
using JobTrail.Api.Tests.Places;
using JobTrail.Application.Activity;
using JobTrail.Application.Sources;
using JobTrail.Domain.Activity;
using JobTrail.Domain.Companies;
using JobTrail.Domain.Postings;
using JobTrail.Domain.Search;
using JobTrail.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace JobTrail.Api.Tests.Sources;

public sealed class PostingFetcherTests : IAsyncLifetime
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 14, 7, 0, 0, TimeSpan.Zero));
    private AiTestDatabase _database = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _database = await AiTestDatabase.CreateAsync(Ct);
        await using var db = _database.CreateContext();
        db.SearchProfiles.Add(new SearchProfile(new SearchProfileDetails(["Backend Developer"], "Example City", 30, [], [], null)));
        await db.SaveChangesAsync(Ct);
    }

    public ValueTask DisposeAsync()
    {
        _database.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task New_postings_land_in_the_inbox_with_their_source_data()
    {
        var provider = new FakeProvider("Bundesagentur", Posting("1", "Muster GmbH", "https://jobs.example.com/1", raw: "{\"id\":1}"));

        var runs = await FetchAsync(provider);

        Assert.Equal(("Bundesagentur", 1, 1, (string?)null), (runs[0].Source, runs[0].Fetched, runs[0].New, runs[0].Error));
        await using var db = _database.CreateContext();
        var posting = await db.JobPostings.SingleAsync(Ct);
        Assert.Equal((PostingStatus.New, "Developer 1"), (posting.Status, posting.Title));
        var sighting = Assert.Single(posting.Sightings);
        Assert.Equal(("Bundesagentur", "1", "https://jobs.example.com/1", "{\"id\":1}"), (sighting.Source, sighting.ExternalId, sighting.Url, sighting.RawData));
        Assert.Equal("Muster GmbH", (await db.Companies.SingleAsync(Ct)).Name);
        Assert.Equal(PostingDataState.NotRequired, posting.DataState);
    }

    [Fact]
    public async Task New_postings_from_sources_with_short_texts_wait_for_the_research()
    {
        var provider = new FakeProvider("Adzuna", Posting("1", "Muster GmbH", "https://jobs.example.com/1") with { NeedsResearch = true });

        await FetchAsync(provider);

        await using var db = _database.CreateContext();
        Assert.Equal(PostingDataState.Pending, (await db.JobPostings.SingleAsync(Ct)).DataState);
    }

    [Fact]
    public async Task Known_postings_are_skipped_within_a_run_and_across_runs()
    {
        var first = new FakeProvider("Bundesagentur",
            Posting("1", "Muster GmbH", "https://jobs.example.com/1"),
            Posting("1", "Muster GmbH", "https://jobs.example.com/1"),
            Posting("2", "Muster GmbH", "https://jobs.example.com/2"));
        await FetchAsync(first);

        // same external ID again, and the same link from another source
        var second = await FetchAsync(
            new FakeProvider("Bundesagentur", Posting("2", "Muster GmbH", null)),
            new FakeProvider("Adzuna", Posting("a-9", "Muster GmbH", "https://jobs.example.com/1/?utm_source=adzuna")));

        Assert.All(second, r => Assert.Equal(0, r.New));
        await using var db = _database.CreateContext();
        Assert.Equal(2, await db.JobPostings.CountAsync(Ct));
        Assert.Equal(1, await db.Companies.CountAsync(Ct));
    }

    [Fact]
    public async Task The_same_job_from_another_source_becomes_a_sighting_and_keeps_its_status()
    {
        await FetchAsync(new FakeProvider("Bundesagentur", Posting("1", "Muster GmbH", null) with { Title = "Backend Developer (m/w/d)", Location = "10115 Example City" }));
        await using (var db = _database.CreateContext())
        {
            (await db.JobPostings.SingleAsync(Ct)).ChangeStatus(PostingStatus.Interesting);
            await db.SaveChangesAsync(Ct);
        }

        var runs = await FetchAsync(new FakeProvider("Adzuna", Posting("a-1", "Muster GmbH", null) with { Title = "Backend-Developer (w/m/d)", Location = "Example City" }));

        Assert.Equal((1, 0), (runs[0].Fetched, runs[0].New));
        await using var check = _database.CreateContext();
        var posting = await check.JobPostings.SingleAsync(Ct);
        Assert.Equal(PostingStatus.Interesting, posting.Status);
        Assert.Equal(["Bundesagentur", "Adzuna"], posting.Sightings.OrderBy(s => s.SeenAt).ThenBy(s => s.Source == "Adzuna").Select(s => s.Source));
    }

    [Fact]
    public async Task The_same_title_in_another_place_or_at_another_company_is_a_new_posting()
    {
        await FetchAsync(new FakeProvider("Bundesagentur",
            Posting("1", "Muster GmbH", null),
            Posting("2", "Muster GmbH", null) with { Title = "Developer 1", Location = "Sample Town" },
            Posting("3", "Beispiel AG", null) with { Title = "Developer 1" }));

        await using var db = _database.CreateContext();
        Assert.Equal(3, await db.JobPostings.CountAsync(Ct));
    }

    [Fact]
    public async Task The_same_job_twice_in_one_run_is_one_posting()
    {
        var runs = await FetchAsync(new FakeProvider("Adzuna", Posting("1", "Muster GmbH", null), Posting("2", "Muster GmbH", null) with { Title = "Developer 1" }));

        Assert.Equal(1, runs[0].New);
        await using var db = _database.CreateContext();
        Assert.Equal(2, (await db.JobPostings.SingleAsync(Ct)).Sightings.Count);
    }

    [Fact]
    public async Task Filtered_postings_are_stored_as_dismissed_with_the_reason()
    {
        await using (var db = _database.CreateContext())
        {
            (await db.SearchProfiles.SingleAsync(Ct)).Update(new SearchProfileDetails(["Developer"], "Example City", 30, [], ["Praktikum"], null));
            await db.SaveChangesAsync(Ct);
        }

        var runs = await FetchAsync(new FakeProvider("Bundesagentur",
            Posting("1", "Muster GmbH", null),
            Posting("2", "Muster GmbH", null) with { Title = "Praktikum Developer" },
            Posting("3", "Muster GmbH", null) with { DistanceKm = 120 }));

        Assert.Equal((3, 1, 2), (runs[0].Fetched, runs[0].New, runs[0].Filtered));
        await using var check = _database.CreateContext();
        var dismissed = await check.JobPostings.Where(p => p.Status == PostingStatus.Dismissed).OrderBy(p => p.Title).ToListAsync(Ct);
        Assert.Equal(
            [new PostingFilter(FilterReason.OutsideRadius, "120"), new PostingFilter(FilterReason.ExcludedWord, "Praktikum")],
            dismissed.Select(p => p.Filter));

        // known now, so not checked again on the next run
        var again = await FetchAsync(new FakeProvider("Bundesagentur", Posting("2", "Muster GmbH", null) with { Title = "Praktikum Developer" }));
        Assert.Equal((0, 0), (again[0].New, again[0].Filtered));
    }

    [Fact]
    public async Task Companies_are_found_by_name_and_alias()
    {
        await using (var db = _database.CreateContext())
        {
            var company = new Company("Muster Holding", CompanyKind.Employer);
            company.AddAliases([CompanyName.Normalize("Muster Group")]);
            db.Companies.Add(company);
            await db.SaveChangesAsync(Ct);
        }

        await FetchAsync(new FakeProvider("Adzuna", Posting("1", "Muster Group AG", null), Posting("2", "Muster Holding GmbH", null)));

        await using var check = _database.CreateContext();
        Assert.Equal(1, await check.Companies.CountAsync(Ct));
        Assert.Equal(2, await check.JobPostings.CountAsync(Ct));
    }

    [Fact]
    public async Task A_failing_source_is_recorded_and_the_others_still_run()
    {
        var failing = new FakeProvider("Bundesagentur") { Error = new HttpRequestException("Service unavailable") };
        var working = new FakeProvider("Adzuna", Posting("1", "Muster GmbH", null));

        var runs = await FetchAsync(failing, working);

        Assert.Equal("Service unavailable", runs[0].Error);
        Assert.NotNull(runs[0].FinishedAt);
        Assert.Equal((1, (string?)null), (runs[1].New, runs[1].Error));
        await using var db = _database.CreateContext();
        Assert.Equal(1, await db.JobPostings.CountAsync(Ct));
    }

    [Fact]
    public async Task Details_are_loaded_for_new_postings_only()
    {
        await FetchAsync(new FakeProvider("Adzuna", Posting("1", "Muster GmbH", null)));
        var provider = new FakeProvider("Adzuna", Posting("1", "Muster GmbH", null), Posting("2", "Muster GmbH", null));

        await FetchAsync(provider);

        Assert.Equal(1, provider.DetailCalls);
        await using var db = _database.CreateContext();
        Assert.Equal("Details for 2", (await db.JobPostings.Include(p => p.Sightings).SingleAsync(p => p.Sightings.Any(s => s.ExternalId == "2"), Ct)).Description);
    }

    [Fact]
    public async Task Disabled_sources_are_not_asked()
    {
        var disabled = new FakeProvider("Adzuna", Posting("1", "Muster GmbH", null)) { IsEnabled = false };

        var runs = await FetchAsync(disabled);

        Assert.Empty(runs);
        Assert.Equal(0, disabled.Calls);
    }

    [Fact]
    public async Task Nothing_is_fetched_without_search_terms()
    {
        await using (var db = _database.CreateContext())
        {
            (await db.SearchProfiles.SingleAsync(Ct)).Update(new SearchProfileDetails([], null, null, [], [], null));
            await db.SaveChangesAsync(Ct);
        }

        var provider = new FakeProvider("Adzuna", Posting("1", "Muster GmbH", null));
        var runs = await FetchAsync(provider);

        Assert.Empty(runs);
        Assert.Equal(0, provider.Calls);
    }

    [Fact]
    public async Task Latest_runs_show_the_newest_run_per_source()
    {
        await FetchAsync(new FakeProvider("Bundesagentur", Posting("1", "Muster GmbH", null)), new FakeProvider("Adzuna"));
        _time.Advance(TimeSpan.FromHours(5));
        await FetchAsync(new FakeProvider("Bundesagentur") { Error = new InvalidOperationException("Broken") });

        await using var db = _database.CreateContext();
        var latest = await Fetcher(db, []).LatestRunsAsync(Ct);

        Assert.Equal(["Bundesagentur", "Adzuna"], latest.Select(r => r.Source));
        Assert.Equal("Broken", latest[0].Error);
    }

    [Fact]
    public async Task Fetched_postings_are_recorded_as_fetched_in_the_activity_log()
    {
        await FetchAsync(new FakeProvider("Adzuna", Posting("1", "Muster GmbH", null)));

        await using var db = _database.CreateContext();
        var entries = await db.ActivityEntries.ToListAsync(Ct);
        Assert.Contains(entries, e => e is { Area: ActivityArea.Posting, Action: ActivityAction.Fetched });
        Assert.Contains(entries, e => e is { Area: ActivityArea.Company, Action: ActivityAction.Fetched });
    }

    private static SourcePosting Posting(string id, string company, string? url, string? raw = null) =>
        new(id, $"Developer {id}", company, url, "Example City", RawData: raw);

    private async Task<IReadOnlyList<FetchRunSummary>> FetchAsync(params FakeProvider[] providers)
    {
        var scope = new ActivityScope();
        await using var db = _database.CreateContext(new ActivityRecorder(scope, _time));
        return await Fetcher(db, providers, scope).FetchAllAsync(Ct);
    }

    private PostingFetcher Fetcher(JobTrailDbContext db, IEnumerable<IJobSourceProvider> providers, ActivityScope? scope = null) =>
        new(db, providers, new PostingIntake(db, _time), TestPlaces.Service, scope ?? new ActivityScope(), _time, NullLogger<PostingFetcher>.Instance);

    private sealed class FakeProvider(string name, params SourcePosting[] postings) : IJobSourceProvider
    {
        public string Name => name;

        public bool IsEnabled { get; init; } = true;

        public Exception? Error { get; init; }

        public int Calls { get; private set; }

        public int DetailCalls { get; private set; }

        public Task<SourcePosting> LoadDetailsAsync(SourcePosting posting, CancellationToken cancellationToken)
        {
            DetailCalls++;
            return Task.FromResult(posting with { Description = $"Details for {posting.ExternalId}" });
        }

        public Task<IReadOnlyList<SourcePosting>> FetchAsync(SearchProfile profile, CancellationToken cancellationToken)
        {
            Calls++;
            return Error is null ? Task.FromResult<IReadOnlyList<SourcePosting>>(postings) : Task.FromException<IReadOnlyList<SourcePosting>>(Error);
        }
    }
}
