using System.Net;
using System.Net.Http.Json;
using JobTrail.Api.Tests.Infrastructure;
using JobTrail.Application.Companies;
using JobTrail.Domain.Applications;
using JobTrail.Domain.Companies;
using JobTrail.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace JobTrail.Api.Tests.Companies;

public sealed class CompanyEndpointTests : IAsyncLifetime
{
    private SignedInApi _api = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient Client => _api.Client;

    public async ValueTask InitializeAsync() => _api = await SignedInApi.StartAsync(Ct);

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task Anonymous_requests_are_rejected()
    {
        var response = await _api.Anonymous.GetAsync("/api/companies", Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Create_get_and_update_a_company()
    {
        var created = await CreateAsync(new CompanyInput("Example Software GmbH", CompanyKind.Employer, "Example City", "https://example.com", "Notes", 4));

        Assert.Equal("Example Software GmbH", created.Name);
        Assert.Equal(4, created.Rating);
        Assert.Empty(created.Contacts);

        var updated = await Client.PutAsJsonAsync($"/api/companies/{created.Id}", new CompanyInput("Example Systems GmbH", CompanyKind.Agency), SignedInApi.Json, Ct)
            .ContinueWith(t => t.Result.ReadAsync<CompanyResponse>(Ct), Ct).Unwrap();
        Assert.Equal("Example Systems GmbH", updated.Name);
        Assert.Equal(CompanyKind.Agency, updated.Kind);
        Assert.Null(updated.Rating);

        var loaded = await Client.GetAsync($"/api/companies/{created.Id}", Ct).ContinueWith(t => t.Result.ReadAsync<CompanyResponse>(Ct), Ct).Unwrap();
        Assert.Equal(updated, loaded with { Contacts = updated.Contacts });
    }

    [Fact]
    public async Task Created_response_points_to_the_company()
    {
        var response = await Client.PostAsJsonAsync("/api/companies", new CompanyInput("Example Software GmbH"), SignedInApi.Json, Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var company = await response.ReadAsync<CompanyResponse>(Ct);
        Assert.Equal($"/api/companies/{company.Id}", response.Headers.Location?.OriginalString);
    }

    [Theory]
    [InlineData("""{"name":"  "}""", "required")]
    [InlineData("""{"name":"Example","rating":7}""", "out_of_range")]
    [InlineData("""{"name":"Example","website":"javascript:alert(1)"}""", "invalid_url")]
    [InlineData("""{"name":"Example","kind":"Unknown"}""", "validation")]
    [InlineData("""{"name":"Example","rating":"4"}""", "validation")]
    public async Task Invalid_input_returns_a_problem_with_a_code(string json, string code)
    {
        var response = await Client.PostAsync("/api/companies", new StringContent(json, System.Text.Encoding.UTF8, "application/json"), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(code, await response.ProblemCodeAsync(Ct));
    }

    [Fact]
    public async Task Unknown_company_returns_not_found()
    {
        var response = await Client.GetAsync($"/api/companies/{Guid.NewGuid()}", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("not_found", await response.ProblemCodeAsync(Ct));
    }

    [Fact]
    public async Task List_is_sorted_searchable_and_hides_archived_companies()
    {
        var beta = await CreateAsync(new CompanyInput("Beta Example AG"));
        var alpha = await CreateAsync(new CompanyInput("Alpha Example GmbH"));
        var archived = await CreateAsync(new CompanyInput("Archived Example GmbH"));
        (await Client.PostAsync($"/api/companies/{archived.Id}/archive", null, Ct)).EnsureSuccessStatusCode();

        Assert.Equal([alpha.Id, beta.Id], (await ListAsync("")).Select(c => c.Id));
        Assert.Equal([alpha.Id, archived.Id, beta.Id], (await ListAsync("?includeArchived=true")).Select(c => c.Id));
        Assert.Equal([beta.Id], (await ListAsync("?search=BETA")).Select(c => c.Id));
        Assert.NotNull((await ListAsync("?includeArchived=true")).Single(c => c.Id == archived.Id).ArchivedAt);
    }

    [Fact]
    public async Task Archived_company_can_be_restored()
    {
        var company = await CreateAsync(new CompanyInput("Example Software GmbH"));
        (await Client.PostAsync($"/api/companies/{company.Id}/archive", null, Ct)).EnsureSuccessStatusCode();

        var archived = await Client.GetAsync($"/api/companies/{company.Id}", Ct).ContinueWith(t => t.Result.ReadAsync<CompanyResponse>(Ct), Ct).Unwrap();
        Assert.NotNull(archived.ArchivedAt);

        (await Client.PostAsync($"/api/companies/{company.Id}/restore", null, Ct)).EnsureSuccessStatusCode();
        Assert.Equal([company.Id], (await ListAsync("")).Select(c => c.Id));
    }

    [Fact]
    public async Task List_counts_active_applications()
    {
        var company = await CreateAsync(new CompanyInput("Example Software GmbH"));
        await using (var scope = _api.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JobTrailDbContext>();
            var archived = new JobApplication(company.Id, ApplicationStatus.Rejected, DateTimeOffset.UtcNow);
            archived.Archive(DateTimeOffset.UtcNow);
            db.Applications.AddRange(new JobApplication(company.Id, ApplicationStatus.Applied, DateTimeOffset.UtcNow), archived);
            await db.SaveChangesAsync(Ct);
        }

        Assert.Equal(1, (await ListAsync("")).Single().ActiveApplicationCount);
        Assert.Equal(1, (await ListAsync("?includeArchived=true")).Single().ActiveApplicationCount);
    }

    [Fact]
    public async Task Unused_company_can_be_deleted()
    {
        var company = await CreateAsync(new CompanyInput("Wrong Example GmbH"));

        var response = await Client.DeleteAsync($"/api/companies/{company.Id}", Ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync($"/api/companies/{company.Id}", Ct)).StatusCode);
    }

    [Fact]
    public async Task Company_with_an_archived_contact_cannot_be_deleted()
    {
        var company = await CreateAsync(new CompanyInput("Example Software GmbH"));
        var contact = await AddContactAsync(company.Id, new ContactInput("Erika Example"));
        (await Client.PostAsync($"/api/contacts/{contact.Id}/archive", null, Ct)).EnsureSuccessStatusCode();

        var response = await Client.DeleteAsync($"/api/companies/{company.Id}", Ct);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("company_in_use", await response.ProblemCodeAsync(Ct));
    }

    [Fact]
    public async Task Contacts_can_be_added_updated_archived_restored_and_deleted()
    {
        var company = await CreateAsync(new CompanyInput("Example Software GmbH"));
        var contact = await AddContactAsync(company.Id, new ContactInput("Erika Example", "Team lead", "erika@example.com", "+49 30 1234567"));
        Assert.Equal(company.Id, contact.CompanyId);

        var updated = await Client.PutAsJsonAsync($"/api/contacts/{contact.Id}", new ContactInput("Erika Example", "Head of development"), SignedInApi.Json, Ct)
            .ContinueWith(t => t.Result.ReadAsync<ContactResponse>(Ct), Ct).Unwrap();
        Assert.Equal("Head of development", updated.Role);
        Assert.Null(updated.Email);

        (await Client.PostAsync($"/api/contacts/{contact.Id}/archive", null, Ct)).EnsureSuccessStatusCode();
        var withArchived = await Client.GetAsync($"/api/companies/{company.Id}", Ct).ContinueWith(t => t.Result.ReadAsync<CompanyResponse>(Ct), Ct).Unwrap();
        Assert.NotNull(Assert.Single(withArchived.Contacts).ArchivedAt);

        (await Client.PostAsync($"/api/contacts/{contact.Id}/restore", null, Ct)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync($"/api/contacts/{contact.Id}", Ct)).StatusCode);
        var afterDelete = await Client.GetAsync($"/api/companies/{company.Id}", Ct).ContinueWith(t => t.Result.ReadAsync<CompanyResponse>(Ct), Ct).Unwrap();
        Assert.Empty(afterDelete.Contacts);
    }

    [Fact]
    public async Task Contact_for_unknown_company_returns_not_found()
    {
        var response = await Client.PostAsJsonAsync($"/api/companies/{Guid.NewGuid()}/contacts", new ContactInput("Erika Example"), SignedInApi.Json, Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private async Task<CompanyResponse> CreateAsync(CompanyInput input) =>
        await (await Client.PostAsJsonAsync("/api/companies", input, SignedInApi.Json, Ct)).ReadAsync<CompanyResponse>(Ct);

    private async Task<ContactResponse> AddContactAsync(Guid companyId, ContactInput input) =>
        await (await Client.PostAsJsonAsync($"/api/companies/{companyId}/contacts", input, SignedInApi.Json, Ct)).ReadAsync<ContactResponse>(Ct);

    private async Task<List<CompanySummary>> ListAsync(string query) =>
        await (await Client.GetAsync($"/api/companies{query}", Ct)).ReadAsync<List<CompanySummary>>(Ct);
}
