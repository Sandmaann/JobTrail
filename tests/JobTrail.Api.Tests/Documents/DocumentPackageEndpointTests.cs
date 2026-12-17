using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using JobTrail.Api.Tests.CoverLetters;
using JobTrail.Api.Tests.Infrastructure;
using JobTrail.Application.Activity;
using JobTrail.Application.Applications;
using JobTrail.Application.Common;
using JobTrail.Application.CoverLetters;
using JobTrail.Application.Documents;
using JobTrail.Application.Pdf;
using JobTrail.Domain.Activity;
using JobTrail.Domain.Applications;
using JobTrail.Domain.CoverLetters;
using JobTrail.Domain.Documents;
using UglyToad.PdfPig;

namespace JobTrail.Api.Tests.Documents;

public sealed class DocumentPackageEndpointTests : IAsyncLifetime
{
    private static readonly byte[] Cv = CoverLetterTestFiles.Template("Lebenslauf", "erika@example.org");
    private static readonly byte[] Reference = CoverLetterTestFiles.Template("Zeugnis", "Muster AG");
    private static readonly byte[] Png = CoverLetterTestFiles.Png;
    private SignedInApi _api = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient Client => _api.Client;

    private string DocumentsRoot => Path.Combine(_api.DataDirectory, "documents");

    public async ValueTask InitializeAsync() => _api = await SignedInApi.StartAsync(Ct);

    public async ValueTask DisposeAsync() => await _api.DisposeAsync();

    [Fact]
    public async Task Documents_are_copied_into_a_folder_of_the_application()
    {
        var application = await CreateApplicationAsync("Muster: GmbH");
        var (documentId, version) = await UploadAsync("Lebenslauf", "Erika Lebenslauf.pdf", Cv);

        var package = (await CreateAsync(application, new CreatePackageInput([version]))).Package;

        Assert.Matches(@"^Bewerbungen/Muster_ GmbH/Initiativbewerbung_\d{4}-\d\d-\d\d$", package.FolderPath);
        var file = Assert.Single(package.Files);
        Assert.Equal((PackageFileKind.MasterDocument, "Lebenslauf", 1, "Erika Lebenslauf.pdf"), (file.Kind, file.DocumentName, file.DocumentVersion, file.FileName));
        Assert.Equal(Cv, await File.ReadAllBytesAsync(Path.Combine(DocumentsRoot, package.FolderPath, file.FileName), Ct));

        // the copy outlives the master document
        (await Client.DeleteAsync($"/api/master-documents/{documentId}", Ct)).EnsureSuccessStatusCode();
        var listed = Assert.Single(await ListAsync(application));
        Assert.Equal("Lebenslauf", Assert.Single(listed.Files).DocumentName);
        var download = await Client.GetAsync($"/api/packages/{package.Id}/files/{file.Id}?download=true", Ct);
        Assert.Equal(Cv, await download.Content.ReadAsByteArrayAsync(Ct));
        Assert.Equal("attachment", download.Content.Headers.ContentDisposition?.DispositionType);
    }

    [Fact]
    public async Task Second_package_of_a_day_gets_its_own_folder()
    {
        var application = await CreateApplicationAsync("Muster GmbH");
        var (_, version) = await UploadAsync("Lebenslauf", "cv.pdf", Cv);

        var first = (await CreateAsync(application, new CreatePackageInput([version]))).Package;
        var second = (await CreateAsync(application, new CreatePackageInput([version]))).Package;

        Assert.Equal(first.FolderPath + " (2)", second.FolderPath);
        Assert.Equal([second.Id, first.Id], (await ListAsync(application)).Select(p => p.Id));
    }

    [Fact]
    public async Task Combined_pdf_has_the_letter_first_and_leaves_out_other_files()
    {
        await SetUpLayoutAsync();
        var application = await CreateApplicationAsync("Muster GmbH", "Guten Tag,\n\nText\n\nViele Grüße");
        var (_, reference) = await UploadAsync("Zeugnis", "zeugnis.pdf", Reference);
        var (_, photo) = await UploadAsync("Foto", "foto.png", Png);
        var (_, cv) = await UploadAsync("Lebenslauf", "cv.pdf", Cv);

        var created = await CreateAsync(
            application, new CreatePackageInput([cv, photo, reference], new CoverLetterPdfInput(), Combine: true, CombinedFileName: "Unterlagen Erika"));

        Assert.Equal(["foto.png"], created.NotCombined);
        Assert.Equal(
            ["Anschreiben_Muster GmbH.pdf", "cv.pdf", "foto.png", "zeugnis.pdf", "Unterlagen Erika.pdf"],
            created.Package.Files.Select(f => f.FileName));
        var bytes = await File.ReadAllBytesAsync(Path.Combine(DocumentsRoot, created.Package.FolderPath, "Unterlagen Erika.pdf"), Ct);
        using var pdf = PdfDocument.Open(bytes);
        Assert.Equal(3, pdf.NumberOfPages);
        Assert.Contains("Guten Tag", pdf.GetPage(1).Text, StringComparison.Ordinal);
        Assert.Contains("Lebenslauf", pdf.GetPage(2).Text, StringComparison.Ordinal);
        Assert.Contains("Zeugnis", pdf.GetPage(3).Text, StringComparison.Ordinal);
        Assert.Equal(("Unterlagen Erika", "Erika Beispiel"), (pdf.Information.Title, pdf.Information.Author));
        Assert.DoesNotContain("PdfPig", Encoding.Latin1.GetString(bytes), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Failed_package_leaves_nothing_behind()
    {
        var application = await CreateApplicationAsync("Muster GmbH");
        var (_, broken) = await UploadAsync("Kaputt", "kaputt.pdf", "%PDF-1.7 broken"u8.ToArray());

        var noLetter = await PostAsync(application, new CreatePackageInput([broken], new CoverLetterPdfInput()));
        var merge = await PostAsync(application, new CreatePackageInput([broken], Combine: true));
        var empty = await PostAsync(application, new CreatePackageInput([]));
        var unknown = await PostAsync(application, new CreatePackageInput([Guid.NewGuid()]));

        Assert.Equal((HttpStatusCode.Conflict, ConflictCodes.CoverLetterMissing), (noLetter.StatusCode, await noLetter.ProblemCodeAsync(Ct)));
        Assert.Equal((HttpStatusCode.UnprocessableEntity, PdfErrorCodes.MergeFailed), (merge.StatusCode, await merge.ProblemCodeAsync(Ct)));
        Assert.Equal((HttpStatusCode.BadRequest, HttpStatusCode.BadRequest), (empty.StatusCode, unknown.StatusCode));
        Assert.Empty(await ListAsync(application));
        Assert.False(Directory.Exists(Path.Combine(DocumentsRoot, "Bewerbungen")));
    }

    [Fact]
    public async Task Own_file_is_added_without_overwriting()
    {
        var application = await CreateApplicationAsync("Muster GmbH");
        var (_, version) = await UploadAsync("Foto", "foto.png", Png);
        var package = (await CreateAsync(application, new CreatePackageInput([version]))).Package;

        var updated = await (await Client.PostAsync($"/api/packages/{package.Id}/files", Form("foto.png", Png), Ct)).ReadAsync<DocumentPackageDto>(Ct);
        var wrong = await Client.PostAsync($"/api/packages/{package.Id}/files", Form("tool.exe", [1, 2, 3]), Ct);

        Assert.Equal(["foto.png", "foto (2).png"], updated.Files.Select(f => f.FileName));
        Assert.Equal(PackageFileKind.Upload, updated.Files[1].Kind);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, wrong.StatusCode);
    }

    [Fact]
    public async Task Creating_and_sending_can_be_recorded_in_the_history()
    {
        var application = await CreateApplicationAsync("Muster GmbH");
        var (_, version) = await UploadAsync("Lebenslauf", "cv.pdf", Cv);
        var package = (await CreateAsync(application, new CreatePackageInput([version], AddHistoryEntry: true))).Package;
        Assert.Null(package.SentAt);

        var sent = await MarkAsync(package.Id, new MarkPackageSentInput(true, AddHistoryEntry: true));
        await MarkAsync(package.Id, new MarkPackageSentInput(true, AddHistoryEntry: true));

        Assert.NotNull(sent.SentAt);
        var history = (await (await Client.GetAsync($"/api/applications/{application}", Ct)).ReadAsync<ApplicationResponse>(Ct)).History;
        Assert.Equal(
            [(HistoryEntryType.Note, "Unterlagen erstellt: cv.pdf"), (HistoryEntryType.Application, "Unterlagen gesendet: cv.pdf")],
            history.OrderBy(h => h.Content, StringComparer.Ordinal).Select(h => (h.Type, h.Content!)));
        Assert.Null((await MarkAsync(package.Id, new MarkPackageSentInput(false))).SentAt);

        var activity = await (await Client.GetAsync("/api/activity", Ct)).ReadAsync<ActivityPage>(Ct);
        var entries = activity.Items.Where(i => i.Area == ActivityArea.DocumentPackage).ToList();
        Assert.Equal([ActivityAction.Changed, ActivityAction.Changed, ActivityAction.Created], entries.Select(e => e.Action));
    }

    [Fact]
    public async Task All_files_can_be_downloaded_as_zip()
    {
        var application = await CreateApplicationAsync("Muster GmbH");
        var (_, cv) = await UploadAsync("Lebenslauf", "Lebenslauf Köln.pdf", Cv);
        var (_, photo) = await UploadAsync("Foto", "foto.png", Png);
        var package = (await CreateAsync(application, new CreatePackageInput([cv, photo]))).Package;

        var response = await Client.GetAsync($"/api/packages/{package.Id}/zip", Ct);

        Assert.Equal("application/zip", response.Content.Headers.ContentType?.MediaType);
        Assert.StartsWith("Muster GmbH_Initiativbewerbung_", response.Content.Headers.ContentDisposition?.FileNameStar, StringComparison.Ordinal);
        await using var zip = new ZipArchive(await response.Content.ReadAsStreamAsync(Ct));
        Assert.Equal(["Lebenslauf Köln.pdf", "foto.png"], zip.Entries.Select(e => e.FullName));
        await using var entry = await zip.Entries[0].OpenAsync(Ct);
        using var content = new MemoryStream();
        await entry.CopyToAsync(content, Ct);
        Assert.Equal(Cv, content.ToArray());

        File.Delete(Path.Combine(DocumentsRoot, package.FolderPath, "foto.png"));
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync($"/api/packages/{package.Id}/zip", Ct)).StatusCode);
    }

    [Fact]
    public async Task Deleting_the_application_keeps_the_folder()
    {
        var application = await CreateApplicationAsync("Muster GmbH");
        var (_, version) = await UploadAsync("Lebenslauf", "cv.pdf", Cv);
        var package = (await CreateAsync(application, new CreatePackageInput([version]))).Package;

        (await Client.DeleteAsync($"/api/applications/{application}", Ct)).EnsureSuccessStatusCode();

        Assert.True(File.Exists(Path.Combine(DocumentsRoot, package.FolderPath, "cv.pdf")));
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync($"/api/packages/{package.Id}/zip", Ct)).StatusCode);
    }

    private async Task SetUpLayoutAsync()
    {
        await Client.PutAsJsonAsync("/api/cover-letter-layout", new CoverLetterLayoutSettings { SenderName = "Erika Beispiel" }, SignedInApi.Json, Ct);
        (CoverLetterFileSlot Slot, string Name, byte[] Content)[] files =
        [
            (CoverLetterFileSlot.Template, "vorlage.pdf", CoverLetterTestFiles.Template("Vorlage", "kontakt@example.org")),
            (CoverLetterFileSlot.TitleFont, "titel.ttf", CoverLetterTestFiles.Font),
            (CoverLetterFileSlot.BodyFont, "text.ttf", CoverLetterTestFiles.Font),
            (CoverLetterFileSlot.BoldFont, "fett.ttf", CoverLetterTestFiles.Font),
        ];
        foreach (var (slot, name, content) in files)
        {
            (await Client.PutAsync($"/api/cover-letter-layout/files/{slot}", Form(name, content), Ct)).EnsureSuccessStatusCode();
        }
    }

    private async Task<Guid> CreateApplicationAsync(string company, string? letter = null)
    {
        var input = new CreateApplicationInput(new ApplicationInput(), ApplicationStatus.Preparing, NewCompany: new NewCompanyInput(company));
        var id = (await (await Client.PostAsJsonAsync("/api/applications", input, SignedInApi.Json, Ct)).ReadAsync<ApplicationResponse>(Ct)).Id;
        if (letter is not null)
        {
            (await Client.PutAsJsonAsync($"/api/applications/{id}/cover-letter", new CoverLetterInput(letter), SignedInApi.Json, Ct)).EnsureSuccessStatusCode();
        }

        return id;
    }

    private async Task<(Guid DocumentId, Guid VersionId)> UploadAsync(string name, string fileName, byte[] content)
    {
        var form = Form(fileName, content);
        form.Add(new StringContent(name), "name");
        form.Add(new StringContent(nameof(MasterDocumentKind.Other)), "kind");
        form.Add(new StringContent("false"), "selectedByDefault");
        var document = await (await Client.PostAsync("/api/master-documents", form, Ct)).ReadAsync<MasterDocumentDto>(Ct);
        return (document.Id, document.Versions[0].Id);
    }

    private Task<HttpResponseMessage> PostAsync(Guid application, CreatePackageInput input) =>
        Client.PostAsJsonAsync($"/api/applications/{application}/packages", input, SignedInApi.Json, Ct);

    private async Task<CreatePackageResponse> CreateAsync(Guid application, CreatePackageInput input) =>
        await (await PostAsync(application, input)).ReadAsync<CreatePackageResponse>(Ct);

    private async Task<List<DocumentPackageDto>> ListAsync(Guid application) =>
        await (await Client.GetAsync($"/api/applications/{application}/packages", Ct)).ReadAsync<List<DocumentPackageDto>>(Ct);

    private async Task<DocumentPackageDto> MarkAsync(Guid id, MarkPackageSentInput input) =>
        await (await Client.PutAsJsonAsync($"/api/packages/{id}/sent", input, SignedInApi.Json, Ct)).ReadAsync<DocumentPackageDto>(Ct);

    private static MultipartFormDataContent Form(string fileName, byte[] content) =>
        new() { { new ByteArrayContent(content), "file", fileName } };
}
