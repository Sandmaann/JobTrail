using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using JobTrail.Api.Tests.Infrastructure;
using JobTrail.Application.Activity;
using JobTrail.Application.Applications;
using JobTrail.Application.Common;
using JobTrail.Application.CoverLetters;
using JobTrail.Application.Pdf;
using JobTrail.Domain.Activity;
using JobTrail.Domain.Applications;
using JobTrail.Domain.CoverLetters;
using UglyToad.PdfPig;

namespace JobTrail.Api.Tests.CoverLetters;

public sealed class CoverLetterLayoutEndpointTests : IAsyncLifetime
{
    private const string Url = "/api/cover-letter-layout";
    private const string Placeholder = "Anschreiben FIRMA";
    private SignedInApi _api = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient Client => _api.Client;

    private string LayoutFolder => Path.Combine(_api.DataDirectory, "documents", "Anschreiben-Layout");

    public async ValueTask InitializeAsync() => _api = await SignedInApi.StartAsync(Ct);

    public async ValueTask DisposeAsync() => await _api.DisposeAsync();

    [Fact]
    public async Task Layout_starts_with_defaults_and_settings_are_saved()
    {
        var initial = await GetAsync();
        Assert.Equal(new CoverLetterLayoutSettings(), initial.Settings);
        Assert.Empty(initial.Files);
        Assert.False(initial.IsComplete);

        var settings = new CoverLetterLayoutSettings { SenderName = " Erika Beispiel ", TitleColor = "#AABBCC", LeftMargin = 30.5 };
        var saved = await (await Client.PutAsJsonAsync(Url, settings, SignedInApi.Json, Ct)).ReadAsync<CoverLetterLayoutDto>(Ct);

        Assert.Equal(settings with { SenderName = "Erika Beispiel", TitleColor = "#aabbcc" }, saved.Settings);
        Assert.Equal(saved.Settings, (await GetAsync()).Settings);
    }

    [Fact]
    public async Task Invalid_settings_are_a_bad_request()
    {
        var color = await Client.PutAsJsonAsync(Url, new CoverLetterLayoutSettings { TextColor = "red" }, SignedInApi.Json, Ct);
        var margin = await Client.PutAsJsonAsync(Url, new CoverLetterLayoutSettings { LeftMargin = -1 }, SignedInApi.Json, Ct);

        Assert.Equal((HttpStatusCode.BadRequest, HttpStatusCode.BadRequest), (color.StatusCode, margin.StatusCode));
    }

    [Fact]
    public async Task Uploaded_file_replaces_the_old_one_and_can_be_removed()
    {
        await UploadAsync(CoverLetterFileSlot.Signature, "alt.png", CoverLetterTestFiles.Png);
        var layout = await (await UploadAsync(CoverLetterFileSlot.Signature, "neu.png", CoverLetterTestFiles.Png)).ReadAsync<CoverLetterLayoutDto>(Ct);

        Assert.Equal("neu.png", Assert.Single(layout.Files).FileName);
        Assert.Equal("neu.png", Path.GetFileName(Assert.Single(Directory.GetFiles(LayoutFolder))));

        var removed = await (await Client.DeleteAsync($"{Url}/files/Signature", Ct)).ReadAsync<CoverLetterLayoutDto>(Ct);
        Assert.Empty(removed.Files);
        Assert.Empty(Directory.GetFiles(LayoutFolder));
        Assert.Equal(HttpStatusCode.NotFound, (await Client.DeleteAsync($"{Url}/files/Signature", Ct)).StatusCode);

        var activity = await (await Client.GetAsync("/api/activity", Ct)).ReadAsync<ActivityPage>(Ct);
        Assert.Equal(
            [new ActivityChange("Signature", "neu.png", null), new ActivityChange("Signature", "alt.png", "neu.png"), new ActivityChange("Signature", null, "alt.png")],
            activity.Items.Where(i => i.Area == ActivityArea.CoverLetterLayout).SelectMany(i => i.Changes));
    }

    [Fact]
    public async Task Wrong_file_types_are_rejected()
    {
        var png = await UploadAsync(CoverLetterFileSlot.Template, "vorlage.pdf", CoverLetterTestFiles.Png);
        var otf = await UploadAsync(CoverLetterFileSlot.TitleFont, "schrift.otf", "OTTO 12345"u8.ToArray());

        Assert.Equal(CoverLetterFileTypes.InvalidLayoutFileCode, await png.ProblemCodeAsync(Ct));
        Assert.Equal(CoverLetterFileTypes.OtfFontCode, await otf.ProblemCodeAsync(Ct));
        Assert.Empty((await GetAsync()).Files);
    }

    [Fact]
    public async Task Pdf_needs_a_complete_layout_and_a_letter()
    {
        var application = await CreateApplicationAsync(null);
        var sample = await Client.PostAsync($"{Url}/sample", null, Ct);
        var noLetter = await RenderAsync(application, new CoverLetterPdfInput());

        Assert.Equal(HttpStatusCode.Conflict, sample.StatusCode);
        Assert.Equal(ConflictCodes.CoverLetterLayoutIncomplete, await sample.ProblemCodeAsync(Ct));
        Assert.Equal(ConflictCodes.CoverLetterMissing, await noLetter.ProblemCodeAsync(Ct));
        Assert.Equal(HttpStatusCode.NotFound, (await RenderAsync(Guid.NewGuid(), new CoverLetterPdfInput())).StatusCode);
    }

    [Fact]
    public async Task Letter_of_an_application_becomes_a_pdf_on_the_template()
    {
        await SetUpLayoutAsync();
        var application = await CreateApplicationAsync("Guten Tag,\n\nich bewerbe mich.\n\nViele Grüße\nErika Beispiel");

        var text = await PdfTextAsync(await RenderAsync(application, new CoverLetterPdfInput(Date: new DateOnly(2026, 12, 17))));
        var changed = await PdfTextAsync(await RenderAsync(application, new CoverLetterPdfInput("Mein Titel", "Kennziffer 12")));

        Assert.DoesNotContain("FIRMA", text, StringComparison.Ordinal);
        foreach (var part in new[] { "kontakt@example.org", "Anschreiben Muster GmbH", "Musterstadt, 17.12.2026", "Initiativbewerbung", "ich bewerbe mich.", "Viele Grüße", "Erika Beispiel" })
        {
            Assert.Contains(part, text, StringComparison.Ordinal);
        }

        Assert.Contains("Mein Titel", changed, StringComparison.Ordinal);
        Assert.Contains("Kennziffer 12", changed, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sample_shows_the_layout()
    {
        await SetUpLayoutAsync();

        Assert.Contains("Beispieltext", await PdfTextAsync(await Client.PostAsync($"{Url}/sample", null, Ct)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Too_long_letter_says_how_many_lines()
    {
        await SetUpLayoutAsync();
        var application = await CreateApplicationAsync(string.Join('\n', Enumerable.Repeat("Zeile", 60)));

        var response = await RenderAsync(application, new CoverLetterPdfInput());

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        Assert.Equal(PdfErrorCodes.TextTooLong, problem.RootElement.GetProperty("code").GetString());
        Assert.True(problem.RootElement.GetProperty("values").GetProperty("lines").GetInt32() > 0);
    }

    private async Task SetUpLayoutAsync()
    {
        var settings = new CoverLetterLayoutSettings { SenderName = "Erika Beispiel", Place = "Musterstadt", PlaceholderTitle = Placeholder };
        await Client.PutAsJsonAsync(Url, settings, SignedInApi.Json, Ct);
        await UploadAsync(CoverLetterFileSlot.Template, "vorlage.pdf", CoverLetterTestFiles.Template(Placeholder, "kontakt@example.org"));
        await UploadAsync(CoverLetterFileSlot.TitleFont, "titel.ttf", CoverLetterTestFiles.Font);
        await UploadAsync(CoverLetterFileSlot.BodyFont, "text.ttf", CoverLetterTestFiles.Font);
        var layout = await (await UploadAsync(CoverLetterFileSlot.BoldFont, "fett.ttf", CoverLetterTestFiles.Font)).ReadAsync<CoverLetterLayoutDto>(Ct);
        Assert.True(layout.IsComplete);
        await UploadAsync(CoverLetterFileSlot.Signature, "unterschrift.png", CoverLetterTestFiles.Png);
    }

    private async Task<Guid> CreateApplicationAsync(string? letter)
    {
        var created = await (await Client.PostAsJsonAsync(
            "/api/applications", new CreateApplicationInput(new ApplicationInput(), ApplicationStatus.Preparing, NewCompany: new NewCompanyInput("Muster GmbH")), SignedInApi.Json, Ct))
            .ReadAsync<ApplicationResponse>(Ct);
        if (letter is not null)
        {
            (await Client.PutAsJsonAsync($"/api/applications/{created.Id}/cover-letter", new CoverLetterInput(letter), SignedInApi.Json, Ct)).EnsureSuccessStatusCode();
        }

        return created.Id;
    }

    private Task<HttpResponseMessage> RenderAsync(Guid application, CoverLetterPdfInput input) =>
        Client.PostAsJsonAsync($"/api/applications/{application}/cover-letter/pdf", input, SignedInApi.Json, Ct);

    private static async Task<string> PdfTextAsync(HttpResponseMessage response)
    {
        Assert.Equal((HttpStatusCode.OK, "application/pdf"), (response.StatusCode, response.Content.Headers.ContentType?.MediaType));
        using var pdf = PdfDocument.Open(await response.Content.ReadAsByteArrayAsync(Ct));
        return pdf.GetPage(1).Text;
    }

    private async Task<CoverLetterLayoutDto> GetAsync() => await (await Client.GetAsync(Url, Ct)).ReadAsync<CoverLetterLayoutDto>(Ct);

    private async Task<HttpResponseMessage> UploadAsync(CoverLetterFileSlot slot, string fileName, byte[] content)
    {
        using var form = new MultipartFormDataContent { { new ByteArrayContent(content), "file", fileName } };
        return await Client.PutAsync($"{Url}/files/{slot}", form, Ct);
    }
}
