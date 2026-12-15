using JobTrail.Api.Tests.Ai;
using JobTrail.Application.Activity;
using JobTrail.Application.Ai;
using JobTrail.Application.Common;
using JobTrail.Application.Research;
using JobTrail.Application.Salary;
using JobTrail.Domain.Companies;
using JobTrail.Domain.Postings;
using JobTrail.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace JobTrail.Api.Tests.Salary;

public sealed class SalaryEstimateServiceTests : IAsyncLifetime
{
    private const string Answer = """
        {"min":55000,"max":68000,"reasoning":"Tarifvertrag TV-L E11.","sources":["https://tarif.example/tv-l"," ","https://de.indeed.com/gehalt","ftp://x.example/a"]}
        """;

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.Zero));
    private AiTestDatabase _database = null!;
    private Guid _postingId;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _database = await AiTestDatabase.CreateAsync(Ct);
        await using var db = _database.CreateContext();
        var company = new Company("Muster GmbH", CompanyKind.Employer);
        var posting = new JobPosting(
            company.Id, new JobPostingDetails("Backend Developer", "Leipzig", Salary: "nach Vereinbarung", Description: "C# und SQL"), _time.GetUtcNow());
        db.Companies.Add(company);
        db.JobPostings.Add(posting);
        _postingId = posting.Id;
        await db.SaveChangesAsync(Ct);
    }

    public ValueTask DisposeAsync()
    {
        _database.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Stores_the_estimate_with_usable_sources_and_keeps_the_advertised_salary()
    {
        var provider = new FakeAiProvider((_, _) => Respond(Answer));

        await using (var db = _database.CreateContext(new ActivityRecorder(new ActivityScope(), _time)))
        {
            var response = await Service(db, provider).EstimateAsync(_postingId, Ct);
            Assert.Equal(55000, response.SalaryEstimate?.Min);
        }

        await using var check = _database.CreateContext();
        var posting = await check.JobPostings.SingleAsync(Ct);
        Assert.Equal("nach Vereinbarung", posting.Salary);
        var estimate = Assert.IsType<SalaryEstimate>(posting.SalaryEstimate);
        Assert.Equal((55000, 68000, "Tarifvertrag TV-L E11.", _time.GetUtcNow()), (estimate.Min, estimate.Max, estimate.Reasoning, estimate.EstimatedAt));
        Assert.Equal(["https://tarif.example/tv-l"], estimate.Sources);
        var request = Assert.Single(provider.Requests);
        Assert.Contains("Title: Backend Developer", request.Input);
        Assert.Contains("Company: Muster GmbH", request.Input);
        Assert.Contains("Salary stated in the posting: nach Vereinbarung", request.Input);
        Assert.Contains("indeed.com", request.WebSearch!.BlockedDomains);
        Assert.Empty(await check.ActivityEntries.ToListAsync(Ct));
        var log = await check.AiCallLogs.SingleAsync(Ct);
        Assert.Equal(("salary", nameof(JobPosting), (Guid?)_postingId), (log.Purpose, log.RelatedEntityType, log.RelatedEntityId));
    }

    [Theory]
    [InlineData("""{"min":70000,"max":60000,"reasoning":"","sources":[]}""")]
    [InlineData("""{"min":null,"max":60000,"reasoning":"","sources":[]}""")]
    [InlineData("""{"min":"viel","max":60000,"reasoning":"","sources":[]}""")]
    public async Task An_unusable_answer_is_an_invalid_response_and_changes_nothing(string answer)
    {
        await using var db = _database.CreateContext();

        var e = await Assert.ThrowsAsync<AiException>(() => Service(db, new FakeAiProvider((_, _) => Respond(answer))).EstimateAsync(_postingId, Ct));

        Assert.Equal(AiErrorCodes.InvalidResponse, e.Code);
        await using var check = _database.CreateContext();
        Assert.Null((await check.JobPostings.SingleAsync(Ct)).SalaryEstimate);
    }

    [Fact]
    public async Task Without_ai_the_estimate_fails_as_unavailable()
    {
        await using var db = _database.CreateContext();

        var e = await Assert.ThrowsAsync<AiException>(() => Service(db, new FakeAiProvider { IsConfigured = false }).EstimateAsync(_postingId, Ct));

        Assert.Equal(AiErrorCodes.Unavailable, e.Code);
    }

    [Fact]
    public async Task An_unknown_posting_is_not_found()
    {
        await using var db = _database.CreateContext();

        await Assert.ThrowsAsync<NotFoundException>(() => Service(db, new FakeAiProvider()).EstimateAsync(Guid.NewGuid(), Ct));
    }

    private static Task<AiProviderResponse> Respond(string json) => Task.FromResult(new AiProviderResponse(json, "fake-model", 100, 20, 0.001m));

    private SalaryEstimateService Service(JobTrailDbContext db, IAiProvider provider) =>
        new(db, new AiClient(provider, db, _time, NullLogger<AiClient>.Instance), Options.Create(new ResearchOptions()), _time);
}
