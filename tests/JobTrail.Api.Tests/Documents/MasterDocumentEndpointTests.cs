using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using JobTrail.Api.Tests.Infrastructure;
using JobTrail.Application.Activity;
using JobTrail.Application.Documents;
using JobTrail.Domain.Activity;
using JobTrail.Domain.Documents;

namespace JobTrail.Api.Tests.Documents;

public sealed class MasterDocumentEndpointTests : IAsyncLifetime
{
    private const string Url = "/api/master-documents";
    private static readonly byte[] Pdf = "%PDF-1.7\nsample cv\n%%EOF"u8.ToArray();
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];
    private SignedInApi _api = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient Client => _api.Client;

    private string DocumentsRoot => Path.Combine(_api.DataDirectory, "documents");

    public async ValueTask InitializeAsync() => _api = await SignedInApi.StartAsync(Ct);

    public async ValueTask DisposeAsync() => await _api.DisposeAsync();

    [Fact]
    public async Task Uploaded_document_is_stored_in_its_folder_and_listed()
    {
        var created = await CreateAsync("Lebenslauf", MasterDocumentKind.Cv, "CV Erika.pdf", Pdf, selectedByDefault: true);

        Assert.Equal("Lebenslauf", created.Name);
        Assert.True(created.SelectedByDefault);
        var version = Assert.Single(created.Versions);
        Assert.Equal((1, "CV Erika.pdf", "application/pdf", (long)Pdf.Length), (version.Number, version.FileName, version.ContentType, version.Size));
        Assert.Equal(Pdf, await File.ReadAllBytesAsync(Path.Combine(DocumentsRoot, "Stammdokumente", "Lebenslauf", "Lebenslauf_v1.pdf"), Ct));
        var listed = Assert.Single(await (await Client.GetAsync(Url, Ct)).ReadAsync<List<MasterDocumentDto>>(Ct));
        Assert.Equal((created.Id, created.Name, created.Kind), (listed.Id, listed.Name, listed.Kind));
        Assert.Equal(created.Versions.Select(v => (v.Id, v.Number, v.FileName)), listed.Versions.Select(v => (v.Id, v.Number, v.FileName)));
    }

    [Fact]
    public async Task New_version_keeps_the_old_file()
    {
        var created = await CreateAsync("Lebenslauf", MasterDocumentKind.Cv, "cv.pdf", Pdf);
        var second = "%PDF-1.7\nnew cv\n%%EOF"u8.ToArray();

        var updated = await (await Client.PostAsync($"{Url}/{created.Id}/versions", Form("cv-neu.pdf", second), Ct)).ReadAsync<MasterDocumentDto>(Ct);

        Assert.Equal([2, 1], updated.Versions.Select(v => v.Number));
        var folder = Path.Combine(DocumentsRoot, "Stammdokumente", "Lebenslauf");
        Assert.Equal(Pdf, await File.ReadAllBytesAsync(Path.Combine(folder, "Lebenslauf_v1.pdf"), Ct));
        Assert.Equal(second, await File.ReadAllBytesAsync(Path.Combine(folder, "Lebenslauf_v2.pdf"), Ct));

        var old = await Client.GetAsync($"{Url}/{created.Id}/versions/{updated.Versions[1].Id}/file", Ct);
        Assert.Equal(Pdf, await old.Content.ReadAsByteArrayAsync(Ct));
        Assert.Equal("application/pdf", old.Content.Headers.ContentType?.MediaType);
        Assert.Equal("inline", old.Content.Headers.ContentDisposition?.DispositionType);

        var download = await Client.GetAsync($"{Url}/{created.Id}/versions/{updated.Versions[0].Id}/file?download=true", Ct);
        Assert.Equal("attachment", download.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal(second, await download.Content.ReadAsByteArrayAsync(Ct));
    }

    [Fact]
    public async Task Existing_file_with_the_same_name_is_not_overwritten()
    {
        var folder = Path.Combine(DocumentsRoot, "Stammdokumente", "Zeugnis");
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, "Zeugnis_v1.png"), "mine", Ct);

        await CreateAsync("Zeugnis", MasterDocumentKind.Reference, "z.png", Png);

        Assert.Equal("mine", await File.ReadAllTextAsync(Path.Combine(folder, "Zeugnis_v1.png"), Ct));
        Assert.Equal(Png, await File.ReadAllBytesAsync(Path.Combine(folder, "Zeugnis_v1 (2).png"), Ct));
    }

    [Theory]
    [InlineData("cv.exe", "%PDF")]
    [InlineData("cv.pdf", "MZ not a pdf")]
    [InlineData("cv.pdf", "")]
    public async Task Wrong_files_are_rejected_and_nothing_is_stored(string fileName, string content)
    {
        var response = await Client.PostAsync(Url, Form(fileName, System.Text.Encoding.ASCII.GetBytes(content), "Lebenslauf", MasterDocumentKind.Cv), Ct);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(DocumentFileTypes.InvalidFileCode, await response.ProblemCodeAsync(Ct));
        Assert.Empty(await (await Client.GetAsync(Url, Ct)).ReadAsync<List<MasterDocumentDto>>(Ct));
        Assert.False(Directory.Exists(Path.Combine(DocumentsRoot, "Stammdokumente", "Lebenslauf"))
            && Directory.EnumerateFiles(Path.Combine(DocumentsRoot, "Stammdokumente", "Lebenslauf")).Any());
    }

    [Fact]
    public async Task Too_large_file_is_rejected()
    {
        var large = new byte[DocumentFileTypes.MaxSize + 1];
        "%PDF"u8.CopyTo(large);

        var response = await Client.PostAsync(Url, Form("big.pdf", large, "Gross", MasterDocumentKind.Other), Ct);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task Missing_name_is_a_bad_request_and_no_file_is_written()
    {
        var response = await Client.PostAsync(Url, Form("cv.pdf", Pdf, " ", MasterDocumentKind.Cv), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False(Directory.Exists(Path.Combine(DocumentsRoot, "Stammdokumente")) && Directory.EnumerateFiles(DocumentsRoot, "*", SearchOption.AllDirectories).Any());
    }

    [Fact]
    public async Task Name_kind_and_default_can_be_changed_and_changes_are_logged()
    {
        var created = await CreateAsync("Zeugnis", MasterDocumentKind.Other, "z.pdf", Pdf);

        var updated = await (await Client.PutAsJsonAsync($"{Url}/{created.Id}", new MasterDocumentInput("Arbeitszeugnis", MasterDocumentKind.Reference, true), SignedInApi.Json, Ct))
            .ReadAsync<MasterDocumentDto>(Ct);
        await Client.PostAsync($"{Url}/{created.Id}/versions", Form("z2.pdf", Pdf), Ct);

        Assert.Equal(("Arbeitszeugnis", MasterDocumentKind.Reference, true), (updated.Name, updated.Kind, updated.SelectedByDefault));
        var page = await (await Client.GetAsync("/api/activity", Ct)).ReadAsync<ActivityPage>(Ct);
        var entries = page.Items.Where(i => i.Area == ActivityArea.MasterDocument).ToList();
        Assert.Equal([ActivityAction.Changed, ActivityAction.Changed, ActivityAction.Created], entries.Select(e => e.Action));
        Assert.Equal([new ActivityChange("Version", "1", "2")], entries[0].Changes);
        Assert.Contains(new ActivityChange("Name", "Zeugnis", "Arbeitszeugnis"), entries[1].Changes);
    }

    [Fact]
    public async Task Deleting_removes_the_record_and_its_files()
    {
        var created = await CreateAsync("Lebenslauf", MasterDocumentKind.Cv, "cv.pdf", Pdf);
        await Client.PostAsync($"{Url}/{created.Id}/versions", Form("cv.pdf", Pdf), Ct);

        var response = await Client.DeleteAsync($"{Url}/{created.Id}", Ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await (await Client.GetAsync(Url, Ct)).ReadAsync<List<MasterDocumentDto>>(Ct));
        Assert.Empty(Directory.EnumerateFiles(Path.Combine(DocumentsRoot, "Stammdokumente", "Lebenslauf")));
        Assert.Equal(HttpStatusCode.NotFound, (await Client.DeleteAsync($"{Url}/{created.Id}", Ct)).StatusCode);
    }

    [Fact]
    public async Task Configured_documents_folder_is_used()
    {
        using var folder = new TempDataDirectory();
        await using var factory = new ApiFactory(_api.DataDirectory, b => b.UseSetting("Documents:RootPath", folder.Path));
        using var client = factory.CreateClient();
        await client.PostAsJsonAsync("/api/auth/login", new { email = "alex@example.org", password = "correct horse battery" }, Ct);

        var response = await client.PostAsync(Url, Form("cv.pdf", Pdf, "Lebenslauf", MasterDocumentKind.Cv), Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.True(File.Exists(Path.Combine(folder.Path, "Stammdokumente", "Lebenslauf", "Lebenslauf_v1.pdf")));
    }

    [Fact]
    public async Task Requires_sign_in()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.Anonymous.GetAsync(Url, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.Anonymous.PostAsync(Url, Form("cv.pdf", Pdf, "x", MasterDocumentKind.Cv), Ct)).StatusCode);
    }

    private async Task<MasterDocumentDto> CreateAsync(string name, MasterDocumentKind kind, string fileName, byte[] content, bool selectedByDefault = false) =>
        await (await Client.PostAsync(Url, Form(fileName, content, name, kind, selectedByDefault), Ct)).ReadAsync<MasterDocumentDto>(Ct);

    private static MultipartFormDataContent Form(string fileName, byte[] content, string? name = null, MasterDocumentKind? kind = null, bool selectedByDefault = false)
    {
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        var form = new MultipartFormDataContent { { file, "file", fileName } };
        if (name is not null)
        {
            form.Add(new StringContent(name), "name");
            form.Add(new StringContent(kind!.Value.ToString()), "kind");
            form.Add(new StringContent(selectedByDefault ? "true" : "false"), "selectedByDefault");
        }

        return form;
    }
}
