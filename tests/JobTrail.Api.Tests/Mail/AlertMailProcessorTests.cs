using System.Text.Json;
using JobTrail.Api.Tests.Ai;
using JobTrail.Api.Tests.Places;
using JobTrail.Application.Activity;
using JobTrail.Application.Ai;
using JobTrail.Application.Capture;
using JobTrail.Application.Mail;
using JobTrail.Application.Sources;
using JobTrail.Domain.Activity;
using JobTrail.Domain.Postings;
using JobTrail.Domain.Search;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace JobTrail.Api.Tests.Mail;

public sealed class AlertMailProcessorTests : IAsyncLifetime
{
    private const string Alert = """
        {"isJobAlert":true,"portal":"StepStone","postings":[
          {"title":"Backend Developer","company":"Muster GmbH","location":"Example City","remote":"Hybrid",
           "url":"https://www.stepstone.example/job/123?tk=abc&utm_source=mail","snippet":"60.000–70.000 €, Homeoffice möglich"},
          {"title":"Praktikum Entwicklung","company":"Beispiel AG","location":"Example City","url":null,"snippet":null},
          {"title":"Data Engineer","company":null,"location":null,"url":"https://www.stepstone.example/job/456","snippet":null}
        ]}
        """;

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero));
    private AiTestDatabase _database = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _database = await AiTestDatabase.CreateAsync(Ct);
        await using var db = _database.CreateContext();
        db.SearchProfiles.Add(new SearchProfile(new SearchProfileDetails(["Developer"], "Example City", 30, [], ["Praktikum"], null)));
        await db.SaveChangesAsync(Ct);
    }

    public ValueTask DisposeAsync()
    {
        _database.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Postings_of_an_alert_mail_land_in_the_inbox()
    {
        var provider = Answering(Alert);

        var result = await ProcessAsync(provider, Mail());

        Assert.Equal(new AlertMailResult(true, 2, 1), result);
        await using var db = _database.CreateContext();
        var posting = await db.JobPostings.SingleAsync(p => p.Status == PostingStatus.New, Ct);
        Assert.Equal(("Backend Developer", "Example City", "60.000–70.000 €, Homeoffice möglich"), (posting.Title, posting.Location, posting.Description));
        Assert.Equal(PostingDataState.Pending, posting.DataState);
        Assert.Equal("Hybrid", posting.Remote);
        var sighting = Assert.Single(posting.Sightings);
        Assert.Equal(("E-Mail: StepStone", "https://www.stepstone.example/job/123?tk=abc&utm_source=mail", "https://www.stepstone.example/job/123"),
            (sighting.Source, sighting.Url, sighting.ExternalId));
        Assert.Contains("Neue Jobs für dich", sighting.RawData);
        Assert.Equal(["Muster GmbH", "Beispiel AG"], await db.Companies.OrderBy(c => c.Name == "Beispiel AG").Select(c => c.Name).ToListAsync(Ct));
        Assert.Contains("Subject: Neue Jobs für dich", provider.Requests[0].Input);
        Assert.Equal("alert-mail", (await db.AiCallLogs.SingleAsync(Ct)).Purpose);
        Assert.All(await db.ActivityEntries.Where(e => e.Area == ActivityArea.Posting).ToListAsync(Ct), e => Assert.Equal(ActivityAction.Fetched, e.Action));
    }

    [Fact]
    public async Task Postings_outside_the_radius_are_filtered_by_their_place_unless_they_mention_remote_work()
    {
        await using (var db = _database.CreateContext())
        {
            (await db.SearchProfiles.SingleAsync(Ct)).Update(new SearchProfileDetails(["Developer"], "Dortmund", 30, [], [], null));
            await db.SaveChangesAsync(Ct);
        }

        const string alert = """
            {"isJobAlert":true,"portal":"XING","postings":[
              {"title":"Far","company":"Muster GmbH","location":"Lüdenscheid","remote":null,"url":"https://jobs.example.com/far","snippet":null},
              {"title":"Far remote","company":"Muster GmbH","location":"Lüdenscheid","remote":"Remote","url":"https://jobs.example.com/remote","snippet":null},
              {"title":"Near","company":"Muster GmbH","location":"Bochum","remote":null,"url":"https://jobs.example.com/near","snippet":null}
            ]}
            """;

        await ProcessAsync(Answering(alert), Mail());

        await using var check = _database.CreateContext();
        var postings = await check.JobPostings.ToDictionaryAsync(p => p.Title, Ct);
        Assert.Equal(PostingStatus.Dismissed, postings["Far"].Status);
        Assert.Equal(FilterReason.OutsideRadius, postings["Far"].Filter!.Reason);
        Assert.Equal(PostingStatus.New, postings["Far remote"].Status);
        Assert.Equal(PostingStatus.New, postings["Near"].Status);
    }

    [Fact]
    public async Task Filters_of_the_search_profile_apply()
    {
        await ProcessAsync(Answering(Alert), Mail());

        await using var db = _database.CreateContext();
        var dismissed = await db.JobPostings.SingleAsync(p => p.Status == PostingStatus.Dismissed, Ct);
        Assert.Equal(("Praktikum Entwicklung", new PostingFilter(FilterReason.ExcludedWord, "Praktikum")), (dismissed.Title, dismissed.Filter));
    }

    [Fact]
    public async Task The_same_postings_in_a_later_mail_are_known()
    {
        await ProcessAsync(Answering(Alert), Mail());

        var again = Alert.Replace("tk=abc", "tk=xyz", StringComparison.Ordinal);
        var result = await ProcessAsync(Answering(again), Mail());

        Assert.Equal(new AlertMailResult(true, 2, 0), result);
        await using var db = _database.CreateContext();
        Assert.Equal(2, await db.JobPostings.CountAsync(Ct));
    }

    [Fact]
    public async Task Mails_without_postings_are_not_alerts()
    {
        var result = await ProcessAsync(Answering("""{"isJobAlert":false,"portal":"LinkedIn","postings":[]}"""), Mail());

        Assert.Equal(new AlertMailResult(false, 0, 0), result);
        await using var db = _database.CreateContext();
        Assert.Equal(0, await db.JobPostings.CountAsync(Ct));
    }

    [Fact]
    public async Task Invalid_answers_fail_the_mail()
    {
        var error = await Assert.ThrowsAsync<AiException>(() => ProcessAsync(Answering("""{"postings":"none"}"""), Mail()));

        Assert.Equal(AiErrorCodes.InvalidResponse, error.Code);
    }

    [Theory]
    [InlineData("StepStone", "E-Mail: StepStone")]
    [InlineData(" ", "E-Mail")]
    [InlineData(null, "E-Mail")]
    public void Source_names_carry_the_portal(string? portal, string expected)
    {
        Assert.Equal(expected, AlertMailProcessor.SourceName(portal));
    }

    [Fact]
    public void Postings_without_link_get_an_id_from_title_company_and_place()
    {
        var extraction = AlertMailProcessor.Parse(JsonDocument.Parse(Alert).RootElement);

        var first = AlertMailProcessor.ToPostings(extraction, Mail());
        var second = AlertMailProcessor.ToPostings(extraction, Mail() with { Text = "other" });

        Assert.StartsWith("sha256:", first[1].ExternalId);
        Assert.Equal(first[1].ExternalId, second[1].ExternalId);
    }

    [Fact]
    public void Long_mails_are_cut()
    {
        var input = AlertMailPrompt.BuildInput(Mail() with { Text = new string('x', AlertMailPrompt.MaxInputCharacters + 10) });

        Assert.EndsWith("[The mail was cut here because it is too long.]", input);
    }

    [Fact]
    public void Mail_tracking_parameters_do_not_make_links_different()
    {
        Assert.True(PostingUrl.SameAs(
            "https://www.linkedin.example/jobs/view/42?trkEmail=a&lipi=b&midToken=c&midSig=d&trk=e",
            "https://www.linkedin.example/jobs/view/42"));
    }

    private static MailContent Mail() =>
        new(new MailSummary("1", "<1@mail.example.com>", "alerts@stepstone.de", "Neue Jobs für dich", new DateTimeOffset(2026, 12, 14, 8, 0, 0, TimeSpan.Zero)),
            "Neue Jobs für dich\nBackend Developer (https://www.stepstone.example/job/123?tk=abc)\nMuster GmbH – Example City",
            null);

    private static FakeAiProvider Answering(string json) =>
        new((_, _) => Task.FromResult(new AiProviderResponse(json, "fake-model", 500, 200, 0.002m)));

    private async Task<AlertMailResult> ProcessAsync(FakeAiProvider provider, MailContent mail)
    {
        var scope = new ActivityScope();
        await using var db = _database.CreateContext(new ActivityRecorder(scope, _time));
        var processor = new AlertMailProcessor(
            db, new AiClient(provider, db, _time, NullLogger<AiClient>.Instance), new PostingIntake(db, _time), TestPlaces.Service, scope);
        return await processor.ProcessAsync(mail, Ct);
    }
}
