using JobTrail.Api.Tests.Ai;
using JobTrail.Application.Activity;
using JobTrail.Application.Ai;
using JobTrail.Application.Common;
using JobTrail.Application.CoverLetters;
using JobTrail.Domain.Applications;
using JobTrail.Domain.Common;
using JobTrail.Domain.Companies;
using JobTrail.Domain.CoverLetters;
using JobTrail.Domain.Postings;
using JobTrail.Domain.Search;
using JobTrail.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace JobTrail.Api.Tests.CoverLetters;

public sealed class CoverLetterServiceTests : IAsyncLifetime
{
    private const string Answer = """{"letter":"  Sehr geehrte Damen und Herren,\n\nich bewerbe mich ...\n\nErika Beispiel  "}""";

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.Zero));
    private AiTestDatabase _database = null!;
    private Guid _companyId;
    private Guid _withPosting;
    private Guid _unsolicited;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _database = await AiTestDatabase.CreateAsync(Ct);
        await using var db = _database.CreateContext();
        var company = new Company("Muster GmbH", CompanyKind.Employer);
        company.UpdateDetails(new CompanyDetails("Leipzig", "https://muster.example", "Private Notiz"));
        var posting = new JobPosting(company.Id, new JobPostingDetails("Backend Developer", "Leipzig", Description: "C# und SQL gesucht"), _time.GetUtcNow());
        var withPosting = new JobApplication(company.Id, ApplicationStatus.Preparing, _time.GetUtcNow(), new ApplicationDetails(JobPostingId: posting.Id));
        var unsolicited = new JobApplication(company.Id, ApplicationStatus.Preparing, _time.GetUtcNow());
        db.Companies.Add(company);
        db.JobPostings.Add(posting);
        db.Applications.AddRange(withPosting, unsolicited);
        db.SearchProfiles.Add(new SearchProfile(new SearchProfileDetails([], null, null, [], [], "Backend mit C#, kein Frontend")));
        db.CoverLetterProfiles.Add(new CoverLetterProfile(new CoverLetterProfileDetails("Erika Beispiel, 5 Jahre C#", "Per Sie, kurz", "Muster-Anschreiben")));
        await db.SaveChangesAsync(Ct);
        (_companyId, _withPosting, _unsolicited) = (company.Id, withPosting.Id, unsolicited.Id);
    }

    public ValueTask DisposeAsync()
    {
        _database.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Draft_uses_profile_cv_guidance_sample_posting_and_instructions_and_is_stored()
    {
        var provider = new FakeAiProvider((_, _) => Respond(Answer));

        CoverLetterResponse response;
        await using (var db = _database.CreateContext(new ActivityRecorder(new ActivityScope(), _time)))
        {
            response = await Service(db, provider).DraftAsync(_withPosting, new CoverLetterDraftInput(" Umzug nach Leipzig erwähnen "), Ct);
        }

        Assert.Equal(new CoverLetterResponse("Sehr geehrte Damen und Herren,\n\nich bewerbe mich ...\n\nErika Beispiel", _time.GetUtcNow()), response);
        var input = Assert.Single(provider.Requests).Input;
        Assert.Contains("Umzug nach Leipzig erwähnen", input);
        Assert.Contains("Per Sie, kurz", input);
        Assert.Contains("Backend mit C#, kein Frontend", input);
        Assert.Contains("Erika Beispiel, 5 Jahre C#", input);
        Assert.Contains("Muster-Anschreiben", input);
        Assert.Contains("Name: Muster GmbH", input);
        Assert.Contains("Title: Backend Developer", input);
        Assert.Contains("C# und SQL gesucht", input);
        Assert.DoesNotContain("Private Notiz", input);

        await using var check = _database.CreateContext();
        Assert.Equal(response.Text, (await check.Applications.SingleAsync(a => a.Id == _withPosting, Ct)).CoverLetter);
        var log = await check.AiCallLogs.SingleAsync(Ct);
        Assert.Equal(("cover-letter", nameof(JobApplication), (Guid?)_withPosting), (log.Purpose, log.RelatedEntityType, log.RelatedEntityId));
        Assert.Empty(await check.ActivityEntries.ToListAsync(Ct));
    }

    [Fact]
    public async Task Draft_for_an_unsolicited_application_says_so()
    {
        var provider = new FakeAiProvider((_, _) => Respond(Answer));
        await using var db = _database.CreateContext();

        await Service(db, provider).DraftAsync(_unsolicited, new CoverLetterDraftInput(null), Ct);

        Assert.Contains("None: unsolicited application.", Assert.Single(provider.Requests).Input);
    }

    [Fact]
    public async Task Draft_needs_a_cv()
    {
        await using (var db = _database.CreateContext())
        {
            (await db.CoverLetterProfiles.SingleAsync(Ct)).Update(new CoverLetterProfileDetails(null, "Per Sie", null));
            await db.SaveChangesAsync(Ct);
        }

        await using var context = _database.CreateContext();
        var provider = new FakeAiProvider((_, _) => Respond(Answer));
        var e = await Assert.ThrowsAsync<ConflictException>(() => Service(context, provider).DraftAsync(_withPosting, new CoverLetterDraftInput(null), Ct));

        Assert.Equal(ConflictCodes.CoverLetterCvMissing, e.Code);
        Assert.Empty(provider.Requests);
    }

    [Theory]
    [InlineData("""{"letter":"  "}""")]
    [InlineData("""{"text":"Hallo"}""")]
    public async Task An_unusable_answer_keeps_the_current_letter(string answer)
    {
        await using (var db = _database.CreateContext())
        {
            await Service(db, new FakeAiProvider()).UpdateAsync(_withPosting, new CoverLetterInput("Mein Text"), Ct);
        }

        await using var context = _database.CreateContext();
        var e = await Assert.ThrowsAsync<AiException>(() =>
            Service(context, new FakeAiProvider((_, _) => Respond(answer))).DraftAsync(_withPosting, new CoverLetterDraftInput(null), Ct));

        Assert.Equal(AiErrorCodes.InvalidResponse, e.Code);
        await using var check = _database.CreateContext();
        Assert.Equal("Mein Text", (await check.Applications.SingleAsync(a => a.Id == _withPosting, Ct)).CoverLetter);
    }

    [Fact]
    public async Task Too_long_instructions_are_rejected()
    {
        await using var db = _database.CreateContext();

        var e = await Assert.ThrowsAsync<DomainException>(() => Service(db, new FakeAiProvider()).DraftAsync(
            _withPosting, new CoverLetterDraftInput(new string('x', CoverLetterService.MaxInstructionsLength + 1)), Ct));

        Assert.Equal(DomainErrorCodes.OutOfRange, e.Code);
    }

    [Fact]
    public async Task Edited_text_is_stored_and_empty_text_removes_the_letter()
    {
        await using var db = _database.CreateContext();
        var service = Service(db, new FakeAiProvider());

        Assert.Equal(new CoverLetterResponse(null, null), await service.GetAsync(_withPosting, Ct));
        Assert.Equal(new CoverLetterResponse("Text", _time.GetUtcNow()), await service.UpdateAsync(_withPosting, new CoverLetterInput(" Text "), Ct));
        Assert.Equal(new CoverLetterResponse(null, null), await service.UpdateAsync(_withPosting, new CoverLetterInput(""), Ct));
        await Assert.ThrowsAsync<NotFoundException>(() => service.GetAsync(_companyId, Ct));
    }

    private static Task<AiProviderResponse> Respond(string json) => Task.FromResult(new AiProviderResponse(json, "fake-model", 100, 20, 0.001m));

    private CoverLetterService Service(JobTrailDbContext db, IAiProvider provider) =>
        new(db, new AiClient(provider, db, _time, NullLogger<AiClient>.Instance), _time);
}
