using System.Net;
using System.Net.Http.Json;
using System.Text;
using JobTrail.Api.Tests.Infrastructure;
using JobTrail.Application.Applications;
using JobTrail.Application.Companies;
using JobTrail.Application.Import;
using JobTrail.Domain.Applications;
using JobTrail.Domain.Companies;

namespace JobTrail.Api.Tests.Import;

/// <summary>Import of the spreadsheet tracker. All rows are invented sample data.</summary>
public sealed class ImportEndpointTests : IAsyncLifetime
{
    private const string ApplicationsHeader =
        "Nr.;Firma;Stelle;Ort;Remote;Quelle;Recruiter / Vermittler;Ansprechpartner;Kontakt (Mail/Tel.);Link Ausschreibung;"
        + "Gehalt laut Stelle (k€);Mein Wunsch genannt (k€);Beworben am;Status;Letzter Kontakt;Tage seit Kontakt;Nächster Schritt;"
        + "Fällig am;Unterlagen gesendet;Interesse (1–5);Notizen";

    private const string HistoryHeader = "Datum;Firma;Art;Mit wem;Was ist passiert;Mein Feedback (lief gut / vergessen / besser machen);Nächster Schritt";

    private static readonly string[] SampleApplications =
    [
        "1;Example Software GmbH;Backend Developer;Example City;hybrid, 2 Tage Büro;LinkedIn;;Robin Example (Team Lead);robin@example.com, +49 30 123456;https://jobs.example.com/1;80.000;85000;03.11.2026;Gespräch;20.11.2026;20;Gespräch vorbereiten;05.12.2026;Anschreiben, CV DE;4;Interessantes Team",
        "2;Sample Robotics AG;Frontend Developer;Sample Town;100 %;Recruiter;Sam Recruiter (Sample Staffing AG);;sam@staffing.example.com;;;;10.11.2026;Beworben;;;Rückmeldung abwarten;24.11.2026;CV EN;3;",
        "3;Initiative Example KG;;;;Karriereseite;;;;;;;;Interesse;;;Anschreiben senden;;;2;Initiativ",
    ];

    private static readonly string[] SampleHistory =
    [
        "03.11.2026;Example Software GmbH;Bewerbung;Online-Portal;Bewerbung gesendet;;Rückmeldung abwarten",
        "20.11.2026;Example Software GmbH;Telefonat;Robin Example (Team Lead);Einladung zum Gespräch;lief gut;Gespräch vorbereiten",
        "10.11.2026;Sample Robotics AG;Bewerbung;;Über Recruiter gesendet;;",
    ];

    private SignedInApi _api = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient Client => _api.Client;

    public async ValueTask InitializeAsync() => _api = await SignedInApi.StartAsync(Ct);

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task Anonymous_requests_are_rejected()
    {
        var response = await _api.Anonymous.PostAsJsonAsync("/api/import/preview", Request(SampleApplications), SignedInApi.Json, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("Erstgespräch", ApplicationStatus.Interview)]
    [InlineData("Fachinterview", ApplicationStatus.TechnicalInterview)]
    public async Task Interview_stage_statuses_are_mapped(string status, ApplicationStatus expected)
    {
        var cells = SampleApplications[0].Split(';');
        cells[13] = status;

        var preview = await PreviewAsync(Request([string.Join(';', cells)]));

        Assert.Equal(expected, Assert.Single(preview.Applications).MappedStatus);
    }

    [Fact]
    public async Task Preview_lists_what_would_be_created_and_writes_nothing()
    {
        var preview = await PreviewAsync(Request(SampleApplications, SampleHistory));

        Assert.True(preview.CanImport);
        Assert.Equal(new ImportSummary(Companies: 4, Contacts: 2, Applications: 3, Postings: 2, HistoryEntries: 3, 0, 0), preview.Summary);
        Assert.All(preview.Applications, a => Assert.Equal(ImportRowAction.Create, a.Action));
        Assert.Equal([2, 3, 4], preview.Applications.Select(a => a.Row));
        Assert.Equal([ApplicationStatus.Interview, ApplicationStatus.Applied, ApplicationStatus.Preparing], preview.Applications.Select(a => a.MappedStatus));
        Assert.All(preview.Applications, a => Assert.True(a.NewCompany));
        Assert.Equal([2, 2, 3], preview.History.Select(h => h.ApplicationRow));
        Assert.Empty(await ListCompaniesAsync());
    }

    [Fact]
    public async Task Import_creates_companies_contacts_postings_applications_and_history()
    {
        var summary = await ImportAsync(Request(SampleApplications, SampleHistory));
        Assert.Equal(3, summary.Applications);

        var companies = await ListCompaniesAsync();
        Assert.Equal(CompanyKind.Agency, companies.Single(c => c.Name == "Sample Staffing AG").Kind);
        var example = companies.Single(c => c.Name == "Example Software GmbH");
        Assert.Equal("Example City", example.Location);

        var company = await (await Client.GetAsync($"/api/companies/{example.Id}", Ct)).ReadAsync<CompanyResponse>(Ct);
        var robin = Assert.Single(company.Contacts);
        Assert.Equal(("Robin Example", "Team Lead", "robin@example.com", "+49 30 123456"), (robin.Name, robin.Role, robin.Email, robin.Phone));

        var list = await (await Client.GetAsync("/api/applications?includeArchived=true", Ct)).ReadAsync<List<ApplicationSummary>>(Ct);
        var application = await GetApplicationAsync(list.Single(a => a.CompanyName == "Example Software GmbH").Id);
        Assert.Equal(ApplicationStatus.Interview, application.Status);
        Assert.Equal(("Backend Developer", "Example City", "hybrid, 2 Tage Büro"), (application.Posting!.Title, application.Posting.Location, application.Posting.Remote));
        var sighting = Assert.Single(application.Posting.Sightings);
        Assert.Equal(("LinkedIn", "https://jobs.example.com/1"), (sighting.Source, sighting.Url));
        Assert.Equal((80000, 85000, 4), (application.PostedSalary, application.SalaryExpectation, application.Interest));
        Assert.Equal(new DateOnly(2026, 11, 3), application.AppliedOn);
        Assert.Equal(("Gespräch vorbereiten", new DateOnly(2026, 12, 5)), (application.NextStep, application.NextStepDue));
        Assert.Equal(("Anschreiben, CV DE", "Interessantes Team", "LinkedIn"), (application.DocumentsSent, application.Notes, application.Source));
        Assert.Equal(robin.Id, application.ContactPersonId);
        Assert.Equal(new DateOnly(2026, 11, 20), application.LastContactOn);
        Assert.Equal(2, application.History.Count);
        var call = application.History.Single(h => h.Type == HistoryEntryType.Call);
        Assert.Equal((HistoryDirection.Incoming, "Robin Example (Team Lead)", "lief gut"), (call.Direction, call.Participant, call.Feedback));
        Assert.Equal(HistoryDirection.Outgoing, application.History.Single(h => h.Type == HistoryEntryType.Application).Direction);

        var viaAgency = await GetApplicationAsync(list.Single(a => a.CompanyName == "Sample Robotics AG").Id);
        Assert.NotNull(viaAgency.RecruiterContactId);
        Assert.Null(viaAgency.ContactPersonId);
        var agency = await (await Client.GetAsync($"/api/companies/{companies.Single(c => c.Name == "Sample Staffing AG").Id}", Ct)).ReadAsync<CompanyResponse>(Ct);
        var recruiter = Assert.Single(agency.Contacts);
        Assert.Equal((viaAgency.RecruiterContactId, "sam@staffing.example.com"), (recruiter.Id, recruiter.Email));

        var unsolicited = await GetApplicationAsync(list.Single(a => a.CompanyName == "Initiative Example KG").Id);
        Assert.Null(unsolicited.Posting);
        Assert.Equal(ApplicationStatus.Preparing, unsolicited.Status);
        Assert.Equal("Anschreiben senden", unsolicited.NextStep);
    }

    [Fact]
    public async Task Importing_again_skips_applications_and_history_already_imported()
    {
        await ImportAsync(Request(SampleApplications, SampleHistory));
        var extraHistory = SampleHistory.Append("01.12.2026;Example Software GmbH;Mail;;Termin bestätigt;;").ToArray();

        var preview = await PreviewAsync(Request(SampleApplications, extraHistory));

        Assert.All(preview.Applications, a => Assert.Equal(ImportRowAction.Skip, a.Action));
        Assert.All(preview.Applications, a => Assert.Contains(a.Problems, p => p.Code == ImportProblemCodes.Duplicate));
        Assert.Equal([ImportRowAction.Skip, ImportRowAction.Skip, ImportRowAction.Skip, ImportRowAction.Create], preview.History.Select(h => h.Action));
        Assert.Equal(new ImportSummary(0, 0, 0, 0, 1, 3, 3), preview.Summary);

        await ImportAsync(Request(SampleApplications, extraHistory));
        var list = await (await Client.GetAsync("/api/applications", Ct)).ReadAsync<List<ApplicationSummary>>(Ct);
        var application = await GetApplicationAsync(list.Single(a => a.CompanyName == "Example Software GmbH").Id);
        Assert.Equal(3, application.History.Count);
        Assert.Equal("Gespräch vorbereiten", application.NextStep);
    }

    [Fact]
    public async Task Unknown_status_needs_a_mapping_before_import()
    {
        string[] rows = ["1;Example Software GmbH;Developer;;;;;;;;;;03.11.2026;Wartet auf Antwort;;;;;;;"];

        var preview = await PreviewAsync(Request(rows));
        Assert.False(preview.CanImport);
        Assert.Equal(["Wartet auf Antwort"], preview.UnknownStatuses);
        Assert.Equal(ImportRowAction.NeedsDecision, preview.Applications.Single().Action);

        var refused = await Client.PostAsJsonAsync("/api/import", Request(rows), SignedInApi.Json, Ct);
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal("import_unresolved", await refused.ProblemCodeAsync(Ct));

        var mapped = Request(rows) with { StatusMappings = new Dictionary<string, ApplicationStatus> { ["wartet auf antwort"] = ApplicationStatus.Applied } };
        var mappedPreview = await PreviewAsync(mapped);
        Assert.True(mappedPreview.CanImport);
        Assert.Equal(ApplicationStatus.Applied, mappedPreview.Applications.Single().MappedStatus);
        Assert.Equal(1, (await ImportAsync(mapped)).Applications);
    }

    [Fact]
    public async Task History_of_a_company_with_several_applications_is_assigned_by_the_user()
    {
        string[] rows =
        [
            "1;Example Software GmbH;Backend Developer;;;;;;;;;;03.11.2026;Beworben;;;;;;;",
            "2;Example Software GmbH;Frontend Developer;;;;;;;;;;04.11.2026;Beworben;;;;;;;",
        ];
        string[] history = ["05.11.2026;Example Software GmbH;Mail;;Eingangsbestätigung;;", "06.11.2026;Example Software GmbH;Mail;;Newsletter;;"];

        var preview = await PreviewAsync(Request(rows, history));
        Assert.False(preview.CanImport);
        Assert.All(preview.History, h => Assert.Equal(ImportRowAction.NeedsDecision, h.Action));
        Assert.Equal([2, 3], preview.History[0].CandidateRows);

        var decided = Request(rows, history) with { HistoryAssignments = [new HistoryAssignment(2, 3), new HistoryAssignment(3, null)] };
        var decidedPreview = await PreviewAsync(decided);
        Assert.True(decidedPreview.CanImport);
        Assert.Equal([ImportRowAction.Create, ImportRowAction.Skip], decidedPreview.History.Select(h => h.Action));
        Assert.Equal(3, decidedPreview.History[0].ApplicationRow);

        await ImportAsync(decided);
        var list = await (await Client.GetAsync("/api/applications", Ct)).ReadAsync<List<ApplicationSummary>>(Ct);
        var frontend = await GetApplicationAsync(list.Single(a => a.Title == "Frontend Developer").Id);
        Assert.Equal("Eingangsbestätigung", Assert.Single(frontend.History).Content);
        Assert.Empty((await GetApplicationAsync(list.Single(a => a.Title == "Backend Developer").Id)).History);
    }

    [Fact]
    public async Task Invalid_values_are_warnings_and_rows_without_company_are_skipped()
    {
        string[] rows =
        [
            "1;Example Software GmbH;Developer;;;;;;;javascript:alert(1);viel;;31.02.2026;Beworben;;;;;;9;",
            "2;;Ohne Firma;;;;;;;;;;;Beworben;;;;;;;",
        ];
        string[] history = ["kein Datum;Example Software GmbH;Mail;;Text;;", "07.11.2026;Unknown Example AG;Mail;;Text;;", "08.11.2026;Example Software GmbH;Brief;;Per Post;;"];

        var preview = await PreviewAsync(Request(rows, history));

        var first = preview.Applications[0];
        Assert.Equal(ImportRowAction.Create, first.Action);
        Assert.Equal(
            [ImportProblemCodes.InvalidUrl, ImportProblemCodes.InvalidNumber, ImportProblemCodes.InvalidDate, ImportProblemCodes.InvalidInterest],
            first.Problems.Select(p => p.Code));
        Assert.Equal(ImportRowAction.Error, preview.Applications[1].Action);
        Assert.Equal(ImportProblemCodes.MissingCompany, Assert.Single(preview.Applications[1].Problems).Code);
        Assert.Equal([ImportRowAction.Error, ImportRowAction.Error, ImportRowAction.Create], preview.History.Select(h => h.Action));
        Assert.Contains(preview.History[1].Problems, p => p.Code == ImportProblemCodes.NoApplication);
        Assert.Equal((HistoryEntryType.Other, ImportProblemCodes.UnknownType), (preview.History[2].MappedType, preview.History[2].Problems.Single().Code));
        Assert.True(preview.CanImport);
        Assert.Equal(1, preview.Summary.Applications);
    }

    [Fact]
    public async Task Missing_columns_and_empty_files_are_file_problems()
    {
        var missing = await PreviewAsync(new ImportRequest(Encoding.UTF8.GetBytes("Name;Stelle\nExample GmbH;Developer\n")));
        Assert.False(missing.CanImport);
        Assert.Equal(new ImportProblem(ImportProblemCodes.MissingColumn, "Firma", "Bewerbungen"), Assert.Single(missing.FileProblems));

        var empty = await PreviewAsync(new ImportRequest([]));
        Assert.Equal(ImportProblemCodes.EmptyFile, Assert.Single(empty.FileProblems).Code);
    }

    [Fact]
    public async Task Reads_comma_separated_windows_1252_files()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var csv = "Firma,Stelle,Beworben am,Status\r\nMüller Example GmbH,Entwickler – Backend,03.11.2026,Beworben\r\n";

        var preview = await PreviewAsync(new ImportRequest(Encoding.GetEncoding(1252).GetBytes(csv)));

        var row = Assert.Single(preview.Applications);
        Assert.Equal(("Müller Example GmbH", "Entwickler – Backend"), (row.Company, row.Title));
    }

    private static ImportRequest Request(string[] applications, string[]? history = null) =>
        new(Csv(ApplicationsHeader, applications), history is null ? null : Csv(HistoryHeader, history));

    private static byte[] Csv(string header, string[] rows) =>
        Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(string.Join("\r\n", rows.Prepend(header)) + "\r\n")).ToArray();

    private async Task<ImportPreview> PreviewAsync(ImportRequest request) =>
        await (await Client.PostAsJsonAsync("/api/import/preview", request, SignedInApi.Json, Ct)).ReadAsync<ImportPreview>(Ct);

    private async Task<ImportSummary> ImportAsync(ImportRequest request) =>
        await (await Client.PostAsJsonAsync("/api/import", request, SignedInApi.Json, Ct)).ReadAsync<ImportSummary>(Ct);

    private async Task<List<CompanySummary>> ListCompaniesAsync() =>
        await (await Client.GetAsync("/api/companies?includeArchived=true", Ct)).ReadAsync<List<CompanySummary>>(Ct);

    private async Task<ApplicationResponse> GetApplicationAsync(Guid id) =>
        await (await Client.GetAsync($"/api/applications/{id}", Ct)).ReadAsync<ApplicationResponse>(Ct);
}
