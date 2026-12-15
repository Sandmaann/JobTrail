using System.Net;
using System.Net.Http.Json;
using JobTrail.Api.Tests.Infrastructure;
using JobTrail.Application.Activity;
using JobTrail.Application.Applications;
using JobTrail.Application.CoverLetters;
using JobTrail.Domain.Activity;
using JobTrail.Domain.Applications;
using JobTrail.Domain.CoverLetters;

namespace JobTrail.Api.Tests.CoverLetters;

public sealed class CoverLetterProfileEndpointTests : IAsyncLifetime
{
    private const string Url = "/api/cover-letter-profile";
    private SignedInApi _api = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient Client => _api.Client;

    public async ValueTask InitializeAsync() => _api = await SignedInApi.StartAsync(Ct);

    public async ValueTask DisposeAsync() => await _api.DisposeAsync();

    [Fact]
    public async Task Profile_is_empty_until_saved()
    {
        Assert.Equal(new CoverLetterProfileDto(null, null, null), await GetAsync());
    }

    [Fact]
    public async Task Saved_profile_is_returned_and_can_be_changed()
    {
        await PutAsync(new CoverLetterProfileDto("Erika Beispiel, Entwicklerin", "Kurz, per Du", null));
        var changed = await PutAsync(new CoverLetterProfileDto("Erika Beispiel, Entwicklerin", "Kurz, per Sie ", "Sehr geehrte ..."));

        Assert.Equal(new CoverLetterProfileDto("Erika Beispiel, Entwicklerin", "Kurz, per Sie", "Sehr geehrte ..."), changed);
        Assert.Equal(changed, await GetAsync());
    }

    [Fact]
    public async Task Too_long_cv_is_a_bad_request()
    {
        var input = new CoverLetterProfileDto(new string('x', CoverLetterProfile.MaxCvLength + 1), null, null);

        var response = await Client.PutAsJsonAsync(Url, input, SignedInApi.Json, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Changes_are_recorded_in_the_activity_log()
    {
        await PutAsync(new CoverLetterProfileDto("CV", null, null));
        await PutAsync(new CoverLetterProfileDto("CV", "Kurz", null));

        var page = await (await Client.GetAsync("/api/activity", Ct)).ReadAsync<ActivityPage>(Ct);

        var entries = page.Items.Where(i => i.Area == ActivityArea.CoverLetterProfile).ToList();
        Assert.Equal([ActivityAction.Changed, ActivityAction.Created], entries.Select(e => e.Action));
        Assert.Equal([new ActivityChange("Guidance", null, "Kurz")], entries[0].Changes);
    }

    [Fact]
    public async Task Cover_letter_of_an_application_can_be_edited_and_a_draft_needs_a_cv()
    {
        var created = await (await Client.PostAsJsonAsync(
            "/api/applications", new CreateApplicationInput(new ApplicationInput(), ApplicationStatus.Preparing, NewCompany: new NewCompanyInput("Muster GmbH")), SignedInApi.Json, Ct))
            .ReadAsync<ApplicationResponse>(Ct);
        var url = $"/api/applications/{created.Id}/cover-letter";

        var saved = await (await Client.PutAsJsonAsync(url, new CoverLetterInput("Sehr geehrte ..."), SignedInApi.Json, Ct)).ReadAsync<CoverLetterResponse>(Ct);
        Assert.Equal("Sehr geehrte ...", saved.Text);
        Assert.Equal("Sehr geehrte ...", (await (await Client.GetAsync(url, Ct)).ReadAsync<CoverLetterResponse>(Ct)).Text);

        var draft = await Client.PostAsJsonAsync($"{url}/draft", new CoverLetterDraftInput(null), SignedInApi.Json, Ct);
        Assert.Equal(HttpStatusCode.Conflict, draft.StatusCode);
        Assert.Contains("cover_letter_cv_missing", await draft.Content.ReadAsStringAsync(Ct));

        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync($"/api/applications/{Guid.NewGuid()}/cover-letter", Ct)).StatusCode);
    }

    [Fact]
    public async Task Profile_requires_sign_in()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.Anonymous.GetAsync(Url, Ct)).StatusCode);
    }

    private async Task<CoverLetterProfileDto> GetAsync() =>
        await (await Client.GetAsync(Url, Ct)).ReadAsync<CoverLetterProfileDto>(Ct);

    private async Task<CoverLetterProfileDto> PutAsync(CoverLetterProfileDto input) =>
        await (await Client.PutAsJsonAsync(Url, input, SignedInApi.Json, Ct)).ReadAsync<CoverLetterProfileDto>(Ct);
}
