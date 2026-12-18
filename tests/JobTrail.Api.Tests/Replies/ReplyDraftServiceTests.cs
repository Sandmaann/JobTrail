using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using JobTrail.Api.Tests.Ai;
using JobTrail.Api.Tests.Infrastructure;
using JobTrail.Application.Ai;
using JobTrail.Application.Applications;
using JobTrail.Application.Common;
using JobTrail.Application.Replies;
using JobTrail.Domain.Applications;
using JobTrail.Domain.Common;
using JobTrail.Domain.Companies;
using JobTrail.Domain.CoverLetters;
using JobTrail.Domain.Postings;
using JobTrail.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace JobTrail.Api.Tests.Replies;

public sealed class ReplyDraftServiceTests : IAsyncLifetime
{
    private const string Message = "Sehr geehrte Frau Beispiel,\nwir laden Sie zum Gespräch am 12.01.2027 ein.\nViele Grüße, Max Muster";

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 16, 9, 0, 0, TimeSpan.Zero));
    private AiTestDatabase _database = null!;
    private Guid _applicationId;
    private Guid _anna;
    private Guid _max;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _database = await AiTestDatabase.CreateAsync(Ct);
        await using var db = _database.CreateContext();
        var company = new Company("Muster GmbH", CompanyKind.Employer);
        company.UpdateDetails(new CompanyDetails("Leipzig", null, "Private Firmennotiz"));
        var posting = new JobPosting(company.Id, new JobPostingDetails("Backend Developer", "Leipzig"), _time.GetUtcNow());
        var max = new Contact(company.Id, new ContactDetails("Max Muster", "Recruiting", "max@muster.example", "0341 000"));
        var anna = new Contact(company.Id, new ContactDetails("Anna Albrecht", "Teamleitung"));
        var archived = new Contact(company.Id, new ContactDetails("Otto Alt"));
        archived.Archive(_time.GetUtcNow());
        var application = new JobApplication(
            company.Id, ApplicationStatus.Applied, _time.GetUtcNow(), new ApplicationDetails(JobPostingId: posting.Id, Notes: "Private Bewerbungsnotiz"));
        application.AddHistoryEntry(new HistoryEntryData(new DateOnly(2026, 12, 1), HistoryEntryType.Application, HistoryDirection.Outgoing, Content: "Bewerbung abgeschickt"));
        application.AddHistoryEntry(new HistoryEntryData(
            new DateOnly(2026, 12, 5), HistoryEntryType.Call, HistoryDirection.Incoming, archived.Id, Content: "Kurzes Telefonat", Feedback: "Private Reflexion"));
        db.Companies.Add(company);
        db.JobPostings.Add(posting);
        db.Contacts.AddRange(max, anna, archived);
        db.Applications.Add(application);
        db.CoverLetterProfiles.Add(new CoverLetterProfile(new CoverLetterProfileDetails("Erika Beispiel, 5 Jahre C#", "Per Sie, kurz", "Muster-Anschreiben")));
        await db.SaveChangesAsync(Ct);
        (_applicationId, _anna, _max) = (application.Id, anna.Id, max.Id);
    }

    public ValueTask DisposeAsync()
    {
        _database.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Draft_sends_message_context_and_returns_the_reply_with_suggestions()
    {
        var provider = new FakeAiProvider((_, _) => Respond("""
            {"subject":" Re: Einladung ","body":"  Sehr geehrter Herr Muster,\n\nvielen Dank ...  ","type":"Interview","receivedOn":"2026-12-15",
             "contact":2,"nextStep":" Gespräch vorbereiten ","nextStepDue":"2027-01-11","status":"Interview"}
            """));

        ReplyDraftResponse response;
        await using (var db = _database.CreateContext())
        {
            response = await Service(db, provider).DraftAsync(_applicationId, new ReplyDraftInput($"  {Message} ", " Termin zusagen "), Ct);
        }

        Assert.Equal("Re: Einladung", response.Subject);
        Assert.Equal("Sehr geehrter Herr Muster,\n\nvielen Dank ...", response.Body);
        Assert.Equal(
            new ReplySuggestions(HistoryEntryType.Interview, new DateOnly(2026, 12, 15), _max, "Gespräch vorbereiten", new DateOnly(2027, 1, 11), ApplicationStatus.Interview),
            response.Suggestions);

        var request = Assert.Single(provider.Requests);
        var input = request.Input;
        Assert.Contains("Today: 2026-12-16", input);
        Assert.Contains("Termin zusagen", input);
        Assert.Contains(Message, input);
        Assert.Contains("Per Sie, kurz", input);
        Assert.Contains("Erika Beispiel, 5 Jahre C#", input);
        Assert.Contains("Company: Muster GmbH", input);
        Assert.Contains("Position: Backend Developer", input);
        Assert.Contains("Status: Applied", input);
        Assert.Contains("Allowed next statuses: Interview, TechnicalInterview, FurtherInterview, Offer, Rejected, Withdrawn", input);
        Assert.Contains("1: Anna Albrecht (Teamleitung)", input);
        Assert.Contains("2: Max Muster (Recruiting)", input);
        Assert.Contains("- 2026-12-01 Application, Outgoing: Bewerbung abgeschickt", input);
        Assert.Contains("- 2026-12-05 Call, Incoming, Otto Alt: Kurzes Telefonat", input);
        Assert.DoesNotContain("3: Otto Alt", input);
        Assert.DoesNotContain("max@muster.example", input);
        Assert.DoesNotContain("0341 000", input);
        Assert.DoesNotContain("Private", input);
        Assert.DoesNotContain("Muster-Anschreiben", input);

        await using var check = _database.CreateContext();
        var log = await check.AiCallLogs.SingleAsync(Ct);
        Assert.Equal(("reply-draft", nameof(JobApplication), (Guid?)_applicationId), (log.Purpose, log.RelatedEntityType, log.RelatedEntityId));
        Assert.Equal(2, (await check.Applications.SingleAsync(Ct)).History.Count);
        Assert.Empty(await check.ActivityEntries.ToListAsync(Ct));
    }

    [Fact]
    public async Task Only_the_newest_history_entries_are_sent_and_long_content_is_cut()
    {
        await using (var db = _database.CreateContext())
        {
            var application = await db.Applications.SingleAsync(Ct);
            for (var day = 1; day <= ReplyDraftPrompt.MaxHistoryEntries; day++)
            {
                application.AddHistoryEntry(new HistoryEntryData(new DateOnly(2026, 12, 6).AddDays(day), HistoryEntryType.Note, HistoryDirection.Internal, Content: $"Notiz {day} " + new string('x', 2000)));
            }

            await db.SaveChangesAsync(Ct);
        }

        var provider = new FakeAiProvider((_, _) => Respond(Minimal));
        await using var context = _database.CreateContext();
        await Service(context, provider).DraftAsync(_applicationId, new ReplyDraftInput(Message, null), Ct);

        var input = Assert.Single(provider.Requests).Input;
        Assert.DoesNotContain("Bewerbung abgeschickt", input);
        Assert.DoesNotContain("Kurzes Telefonat", input);
        Assert.Contains("Notiz 1 ", input);
        Assert.Contains("Notiz 10 ", input);
        Assert.Contains(new string('x', ReplyDraftPrompt.MaxHistoryContentLength - 8) + " [cut]", input);
    }

    [Theory]
    [InlineData("""{"type":"Note","receivedOn":"15.12.2026","contact":3,"nextStep":" ","nextStepDue":"bald","status":"Preparing"}""")]
    [InlineData("""{"type":"Banana","receivedOn":null,"contact":0,"nextStep":null,"nextStepDue":null,"status":"Applied"}""")]
    [InlineData("""{"type":"Application","receivedOn":null,"contact":null,"nextStep":null,"nextStepDue":null,"status":"Unknown"}""")]
    public void Suggestions_that_do_not_fit_are_dropped(string fields)
    {
        var json = JsonDocument.Parse(fields.Insert(1, "\"subject\":\" \",\"body\":\"Hallo\",")).RootElement;

        var response = ReplyDraftService.Parse(json, ApplicationStatus.Applied, [_anna, _max]);

        Assert.Equal(new ReplyDraftResponse(null, "Hallo", new ReplySuggestions(HistoryEntryType.Mail, null, null, null, null, null)), response);
    }

    [Theory]
    [InlineData("""{"subject":null,"body":"  ","type":"Mail"}""")]
    [InlineData("""{"text":"Hallo"}""")]
    [InlineData("""{"body":"Hallo","contact":"eins"}""")]
    public void An_unusable_answer_is_an_invalid_response(string answer)
    {
        var e = Assert.Throws<AiException>(() => ReplyDraftService.Parse(JsonDocument.Parse(answer).RootElement, ApplicationStatus.Applied, []));

        Assert.Equal(AiErrorCodes.InvalidResponse, e.Code);
    }

    [Fact]
    public async Task Without_cv_and_history_the_draft_still_works()
    {
        await using (var db = _database.CreateContext())
        {
            db.CoverLetterProfiles.Remove(await db.CoverLetterProfiles.SingleAsync(Ct));
            await db.SaveChangesAsync(Ct);
        }

        var provider = new FakeAiProvider((_, _) => Respond(Minimal));
        await using var context = _database.CreateContext();
        var response = await Service(context, provider).DraftAsync(_applicationId, new ReplyDraftInput(Message, null), Ct);

        Assert.Equal("Danke", response.Body);
        Assert.DoesNotContain("Applicant's CV", Assert.Single(provider.Requests).Input);
    }

    [Theory]
    [InlineData(" ", null, DomainErrorCodes.Required)]
    [InlineData("x", ReplyDraftService.MaxInstructionsLength + 1, DomainErrorCodes.OutOfRange)]
    [InlineData(null, null, DomainErrorCodes.OutOfRange)]
    public async Task Invalid_input_is_rejected_before_calling_the_ai(string? message, int? instructionsLength, string code)
    {
        var provider = new FakeAiProvider((_, _) => Respond(Minimal));
        await using var db = _database.CreateContext();
        var input = new ReplyDraftInput(
            message ?? new string('x', ReplyDraftService.MaxMessageLength + 1),
            instructionsLength is { } length ? new string('x', length) : null);

        var e = await Assert.ThrowsAsync<DomainException>(() => Service(db, provider).DraftAsync(_applicationId, input, Ct));

        Assert.Equal(code, e.Code);
        Assert.Empty(provider.Requests);
    }

    [Fact]
    public async Task Unknown_application_is_not_found()
    {
        await using var db = _database.CreateContext();

        await Assert.ThrowsAsync<NotFoundException>(() =>
            Service(db, new FakeAiProvider()).DraftAsync(Guid.NewGuid(), new ReplyDraftInput(Message, null), Ct));
    }

    private const string Minimal =
        """{"subject":null,"body":"Danke","type":"Mail","receivedOn":null,"contact":null,"nextStep":null,"nextStepDue":null,"status":null}""";

    private static Task<AiProviderResponse> Respond(string json) => Task.FromResult(new AiProviderResponse(json, "fake-model", 100, 20, 0.001m));

    private ReplyDraftService Service(JobTrailDbContext db, IAiProvider provider) =>
        new(db, new AiClient(provider, db, _time, NullLogger<AiClient>.Instance), _time);
}

public sealed class ReplyDraftEndpointTests : IAsyncLifetime
{
    private SignedInApi _api = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => _api = await SignedInApi.StartAsync(Ct);

    public async ValueTask DisposeAsync() => await _api.DisposeAsync();

    [Fact]
    public async Task Draft_without_ai_is_unavailable_empty_message_is_bad_and_unknown_application_not_found()
    {
        var created = await (await _api.Client.PostAsJsonAsync(
            "/api/applications", new CreateApplicationInput(new ApplicationInput(), ApplicationStatus.Applied, NewCompany: new NewCompanyInput("Muster GmbH")), SignedInApi.Json, Ct))
            .ReadAsync<ApplicationResponse>(Ct);

        var withoutAi = await _api.Client.PostAsJsonAsync($"/api/applications/{created.Id}/reply-draft", new ReplyDraftInput("Hallo", null), SignedInApi.Json, Ct);
        var empty = await _api.Client.PostAsJsonAsync($"/api/applications/{created.Id}/reply-draft", new ReplyDraftInput(" ", null), SignedInApi.Json, Ct);
        var unknown = await _api.Client.PostAsJsonAsync($"/api/applications/{Guid.NewGuid()}/reply-draft", new ReplyDraftInput("Hallo", null), SignedInApi.Json, Ct);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, withoutAi.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }
}
