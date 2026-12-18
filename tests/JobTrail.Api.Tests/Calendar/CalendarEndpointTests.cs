using System.Net;
using System.Net.Http.Json;
using JobTrail.Api.Tests.Infrastructure;
using JobTrail.Application.Applications;
using JobTrail.Application.Calendar;
using JobTrail.Application.Postings;
using JobTrail.Domain.Applications;

namespace JobTrail.Api.Tests.Calendar;

public sealed class CalendarEndpointTests : IAsyncLifetime
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.Now);

    private SignedInApi _api = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient Client => _api.Client;

    public async ValueTask InitializeAsync() => _api = await SignedInApi.StartAsync(Ct);

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task Anonymous_requests_are_rejected() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.Anonymous.GetAsync(Url(Today, Today), Ct)).StatusCode);

    [Fact]
    public async Task Lists_next_steps_and_history_in_the_range_by_date()
    {
        var application = await CreateAsync("Example Software GmbH", "Developer", "Prepare interview", Today.AddDays(3));
        await AddHistoryAsync(application.Id, Today.AddDays(5), HistoryEntryType.Interview, "Video call");
        await AddHistoryAsync(application.Id, Today.AddDays(-1), HistoryEntryType.Mail, "Invitation");
        await AddHistoryAsync(application.Id, Today.AddDays(-40), HistoryEntryType.Application, "Too early");
        await CreateAsync("Sample Logistics AG", null, "Call back", Today.AddDays(30));

        var entries = await GetAsync(Today.AddDays(-7), Today.AddDays(7));

        Assert.Equal(
            [
                (Today.AddDays(-1), CalendarEntryKind.History, "Invitation"),
                (Today.AddDays(3), CalendarEntryKind.NextStep, "Prepare interview"),
                (Today.AddDays(5), CalendarEntryKind.History, "Video call"),
            ],
            entries.Select(e => (e.Date, e.Kind, e.Text)));
        var interview = entries[2];
        Assert.Equal(HistoryEntryType.Interview, interview.HistoryType);
        Assert.NotNull(interview.HistoryEntryId);
        Assert.Equal(("Example Software GmbH", "Developer", application.Id), (interview.CompanyName, interview.Title, interview.ApplicationId));
    }

    [Fact]
    public async Task Archived_applications_are_left_out()
    {
        var application = await CreateAsync("Example Software GmbH", null, "Follow up", Today);
        Assert.Single(await GetAsync(Today, Today));

        (await Client.PostAsync($"/api/applications/{application.Id}/archive", null, Ct)).EnsureSuccessStatusCode();

        Assert.Empty(await GetAsync(Today, Today));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(0, 63)]
    public async Task Invalid_ranges_are_refused(int fromOffset, int toOffset)
    {
        var response = await Client.GetAsync(Url(Today.AddDays(fromOffset), Today.AddDays(toOffset)), Ct);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static string Url(DateOnly from, DateOnly to) => $"/api/calendar?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}";

    private async Task<IReadOnlyList<CalendarEntry>> GetAsync(DateOnly from, DateOnly to) =>
        (await Client.GetFromJsonAsync<List<CalendarEntry>>(Url(from, to), SignedInApi.Json, Ct))!;

    private async Task<ApplicationResponse> CreateAsync(string company, string? title, string nextStep, DateOnly due)
    {
        var response = await Client.PostAsJsonAsync("/api/applications", new CreateApplicationInput(
            new ApplicationInput(NextStep: nextStep, NextStepDue: due),
            ApplicationStatus.Applied,
            NewCompany: new NewCompanyInput(company),
            NewPosting: title is null ? null : new NewJobPostingInput(title)), SignedInApi.Json, Ct);
        response.EnsureSuccessStatusCode();
        return await response.ReadAsync<ApplicationResponse>(Ct);
    }

    private async Task AddHistoryAsync(Guid applicationId, DateOnly on, HistoryEntryType type, string content) =>
        (await Client.PostAsJsonAsync($"/api/applications/{applicationId}/history",
            new HistoryEntryInput(on, type, HistoryDirection.Incoming, Content: content), SignedInApi.Json, Ct)).EnsureSuccessStatusCode();
}
