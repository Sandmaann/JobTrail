using System.Net;
using System.Net.Http.Json;
using JobTrail.Api.Tests.Infrastructure;
using JobTrail.Application.Activity;
using JobTrail.Application.Applications;
using JobTrail.Application.Companies;
using JobTrail.Domain.Activity;
using JobTrail.Domain.Applications;

namespace JobTrail.Api.Tests.Replies;

public sealed class ReplyCompleteEndpointTests : IAsyncLifetime
{
    private static readonly DateOnly Day = new(2026, 12, 15);

    private SignedInApi _api = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient Client => _api.Client;

    public async ValueTask InitializeAsync() => _api = await SignedInApi.StartAsync(Ct);

    public async ValueTask DisposeAsync() => await _api.DisposeAsync();

    [Fact]
    public async Task Both_entries_are_linked_the_direction_is_set_and_the_status_changes()
    {
        var application = await CreateAsync();
        var contact = await (await Client.PostAsJsonAsync($"/api/companies/{application.Company.Id}/contacts", new ContactInput("Max Muster"), SignedInApi.Json, Ct))
            .ReadAsync<ContactResponse>(Ct);

        var response = await CompleteAsync(application.Id, new CompleteReplyInput(
            Incoming: new HistoryEntryInput(Day, HistoryEntryType.Interview, HistoryDirection.Outgoing, contact.Id, Content: "Einladung", NextStep: "Vorbereiten", NextStepDue: Day.AddDays(20)),
            Reply: new HistoryEntryInput(Day.AddDays(1), HistoryEntryType.Mail, HistoryDirection.Incoming, contact.Id, Content: "Zusage", InReplyToId: Guid.NewGuid()),
            Status: ApplicationStatus.Interview));

        var result = await response.ReadAsync<ApplicationResponse>(Ct);
        Assert.Equal(ApplicationStatus.Interview, result.Status);
        Assert.Equal(("Vorbereiten", (DateOnly?)Day.AddDays(20)), (result.NextStep, result.NextStepDue));
        var incoming = result.History.Single(e => e.Content == "Einladung");
        var reply = result.History.Single(e => e.Content == "Zusage");
        Assert.Equal((HistoryDirection.Incoming, HistoryEntryType.Interview, (Guid?)contact.Id, (Guid?)null), (incoming.Direction, incoming.Type, incoming.ContactId, incoming.InReplyToId));
        Assert.Equal((HistoryDirection.Outgoing, (Guid?)incoming.Id, Day.AddDays(1)), (reply.Direction, reply.InReplyToId, reply.OccurredOn));

        var activity = await (await Client.GetAsync("/api/activity", Ct)).ReadAsync<ActivityPage>(Ct);
        Assert.Equal(2, activity.Items.Count(i => i.Area == ActivityArea.HistoryEntry && i.Action == ActivityAction.Created));
        Assert.Contains(activity.Items, i => i.Area == ActivityArea.Application && i.Changes.Any(c => c.Field == "Status"));
    }

    [Fact]
    public async Task Only_the_incoming_message_can_be_recorded()
    {
        var application = await CreateAsync();

        var result = await (await CompleteAsync(application.Id, new CompleteReplyInput(
            new HistoryEntryInput(Day, HistoryEntryType.Rejection, HistoryDirection.Internal, Content: "Absage"), null))).ReadAsync<ApplicationResponse>(Ct);

        var entry = Assert.Single(result.History);
        Assert.Equal((HistoryDirection.Incoming, HistoryEntryType.Rejection), (entry.Direction, entry.Type));
        Assert.Equal(ApplicationStatus.Applied, result.Status);
    }

    [Fact]
    public async Task Only_the_reply_can_be_recorded_and_may_refer_to_an_existing_entry()
    {
        var application = await CreateAsync();
        var withMail = await (await Client.PostAsJsonAsync($"/api/applications/{application.Id}/history",
            new HistoryEntryInput(Day, HistoryEntryType.Mail, HistoryDirection.Incoming, Content: "Frage"), SignedInApi.Json, Ct)).ReadAsync<ApplicationResponse>(Ct);
        var mail = Assert.Single(withMail.History);

        var result = await (await CompleteAsync(application.Id, new CompleteReplyInput(
            null, new HistoryEntryInput(Day, HistoryEntryType.Mail, HistoryDirection.Internal, Content: "Antwort", InReplyToId: mail.Id)))).ReadAsync<ApplicationResponse>(Ct);

        var reply = result.History.Single(e => e.Content == "Antwort");
        Assert.Equal((HistoryDirection.Outgoing, (Guid?)mail.Id), (reply.Direction, reply.InReplyToId));
    }

    [Fact]
    public async Task Only_the_status_can_be_changed()
    {
        var application = await CreateAsync();

        var result = await (await CompleteAsync(application.Id, new CompleteReplyInput(null, null, ApplicationStatus.Rejected))).ReadAsync<ApplicationResponse>(Ct);

        Assert.Equal(ApplicationStatus.Rejected, result.Status);
        Assert.Empty(result.History);
    }

    [Fact]
    public async Task Nothing_requested_is_a_bad_request()
    {
        var application = await CreateAsync();

        var response = await CompleteAsync(application.Id, new CompleteReplyInput(null, null));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("required", await response.ProblemCodeAsync(Ct));
    }

    [Fact]
    public async Task A_status_change_that_is_not_allowed_saves_nothing()
    {
        var application = await CreateAsync();

        var response = await CompleteAsync(application.Id, new CompleteReplyInput(
            new HistoryEntryInput(Day, HistoryEntryType.Mail, HistoryDirection.Incoming, Content: "Nachricht"),
            new HistoryEntryInput(Day, HistoryEntryType.Mail, HistoryDirection.Outgoing, Content: "Antwort"),
            ApplicationStatus.Preparing));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("invalid_status_transition", await response.ProblemCodeAsync(Ct));
        var unchanged = await (await Client.GetAsync($"/api/applications/{application.Id}", Ct)).ReadAsync<ApplicationResponse>(Ct);
        Assert.Empty(unchanged.History);
        Assert.Equal(ApplicationStatus.Applied, unchanged.Status);
    }

    [Fact]
    public async Task An_unknown_contact_saves_nothing_and_an_unknown_application_is_not_found()
    {
        var application = await CreateAsync();

        var badContact = await CompleteAsync(application.Id, new CompleteReplyInput(
            new HistoryEntryInput(Day, HistoryEntryType.Mail, HistoryDirection.Incoming, Content: "Nachricht"),
            new HistoryEntryInput(Day, HistoryEntryType.Mail, HistoryDirection.Outgoing, Guid.NewGuid(), Content: "Antwort")));
        var unknown = await CompleteAsync(Guid.NewGuid(), new CompleteReplyInput(null, null, ApplicationStatus.Rejected));

        Assert.Equal(HttpStatusCode.BadRequest, badContact.StatusCode);
        Assert.Empty((await (await Client.GetAsync($"/api/applications/{application.Id}", Ct)).ReadAsync<ApplicationResponse>(Ct)).History);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    private async Task<ApplicationResponse> CreateAsync() =>
        await (await Client.PostAsJsonAsync(
            "/api/applications", new CreateApplicationInput(new ApplicationInput(), ApplicationStatus.Applied, NewCompany: new NewCompanyInput("Muster GmbH")), SignedInApi.Json, Ct))
            .ReadAsync<ApplicationResponse>(Ct);

    private Task<HttpResponseMessage> CompleteAsync(Guid id, CompleteReplyInput input) =>
        Client.PostAsJsonAsync($"/api/applications/{id}/reply-complete", input, SignedInApi.Json, Ct);
}
