using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using JobTrail.Api.Mcp;
using JobTrail.Api.Tests.Infrastructure;
using JobTrail.Application.Tokens;
using JobTrail.Domain.Applications;
using JobTrail.Domain.Companies;
using JobTrail.Domain.Postings;
using JobTrail.Domain.Tokens;
using JobTrail.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace JobTrail.Api.Tests.Mcp;

public sealed class McpServerTests : IAsyncLifetime
{
    private static readonly McpFunction[] Reading =
    [
        McpFunction.SearchPostings, McpFunction.GetPosting, McpFunction.ListInbox, McpFunction.SearchCompanies,
        McpFunction.GetCompany, McpFunction.ListApplications, McpFunction.GetApplication, McpFunction.GetSearchProfile,
    ];

    private SignedInApi _api = null!;
    private Guid _companyId;
    private Guid _postingId;
    private Guid _applicationId;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _api = await SignedInApi.StartAsync(Ct);
        using var scope = _api.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JobTrailDbContext>();
        var now = DateTimeOffset.UtcNow;
        var company = new Company("Muster GmbH", CompanyKind.Employer);
        var posting = new JobPosting(company.Id, new JobPostingDetails("Backend Developer", "Leipzig", Description: "C# und " + new string('x', 9000)), now);
        posting.AddSighting("Manual", "https://karriere.muster.example/42", now);
        var other = new JobPosting(company.Id, new JobPostingDetails("Frontend Developer", "Berlin"), now.AddMinutes(1), PostingStatus.New);
        var application = new JobApplication(company.Id, ApplicationStatus.Applied, now, new ApplicationDetails(JobPostingId: posting.Id));
        db.Companies.Add(company);
        db.JobPostings.AddRange(posting, other);
        db.Applications.Add(application);
        await db.SaveChangesAsync(Ct);
        (_companyId, _postingId, _applicationId) = (company.Id, posting.Id, application.Id);
    }

    public async ValueTask DisposeAsync() => await _api.DisposeAsync();

    [Fact]
    public async Task Without_a_token_or_with_the_session_cookie_there_is_no_access()
    {
        var initialize = new { jsonrpc = "2.0", id = 1, method = "initialize", @params = new { protocolVersion = "2025-06-18", capabilities = new { }, clientInfo = new { name = "test", version = "1" } } };

        Assert.Equal(HttpStatusCode.Unauthorized, (await Post(_api.Anonymous, initialize)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post(_api.Client, initialize)).StatusCode);
    }

    [Fact]
    public async Task A_token_sees_and_calls_only_its_functions()
    {
        await using var client = await ConnectAsync([McpFunction.SearchPostings, McpFunction.GetPosting]);

        var tools = await client.ListToolsAsync(cancellationToken: Ct);
        Assert.Equal([McpToolNames.SearchPostings, McpToolNames.GetPosting], tools.Select(t => t.Name).Order().Reverse());

        var denied = await client.CallToolAsync(McpToolNames.GetSearchProfile, cancellationToken: Ct);
        Assert.True(denied.IsError);
        Assert.Contains("may not use 'get_search_profile'", Text(denied));
    }

    [Fact]
    public async Task A_token_without_functions_sees_no_tools()
    {
        await using var client = await ConnectAsync([]);

        Assert.Empty(await client.ListToolsAsync(cancellationToken: Ct));
    }

    [Fact]
    public async Task Reading_functions_return_compact_data()
    {
        await using var client = await ConnectAsync(Reading);

        var search = Json(await CallAsync(client, McpToolNames.SearchPostings, new() { ["query"] = "backend leipzig" }));
        Assert.Equal(1, search.GetProperty("total").GetInt32());
        var hit = search.GetProperty("items")[0];
        Assert.Equal(("Backend Developer", "Muster GmbH", "https://karriere.muster.example/42"),
            (hit.GetProperty("title").GetString(), hit.GetProperty("companyName").GetString(), hit.GetProperty("url").GetString()));

        var posting = Json(await CallAsync(client, McpToolNames.GetPosting, new() { ["id"] = _postingId }));
        Assert.EndsWith("[…gekürzt]", posting.GetProperty("description").GetString());
        Assert.True(posting.GetProperty("description").GetString()!.Length < 8100);

        var inbox = Json(await CallAsync(client, McpToolNames.ListInbox, new() { ["limit"] = 5 }));
        Assert.Equal("Frontend Developer", inbox.GetProperty("items")[0].GetProperty("title").GetString());

        var companies = Json(await CallAsync(client, McpToolNames.SearchCompanies, new() { ["name"] = "muster" }));
        Assert.Equal(1, companies.GetProperty("total").GetInt32());

        var company = Json(await CallAsync(client, McpToolNames.GetCompany, new() { ["id"] = _companyId }));
        Assert.Equal(2, company.GetProperty("postings").GetArrayLength());
        Assert.Equal(1, company.GetProperty("applications").GetArrayLength());

        var applications = Json(await CallAsync(client, McpToolNames.ListApplications, new() { ["status"] = "Applied" }));
        Assert.Equal(_applicationId, applications.GetProperty("items")[0].GetProperty("id").GetGuid());

        var application = Json(await CallAsync(client, McpToolNames.GetApplication, new() { ["id"] = _applicationId }));
        Assert.Equal("Backend Developer", application.GetProperty("posting").GetProperty("title").GetString());

        var profile = Json(await CallAsync(client, McpToolNames.GetSearchProfile, []));
        Assert.Equal(0, profile.GetProperty("searchTerms").GetArrayLength());
    }

    [Fact]
    public async Task Unknown_records_give_a_clear_error()
    {
        await using var client = await ConnectAsync(Reading);

        var result = await client.CallToolAsync(McpToolNames.GetPosting, new Dictionary<string, object?> { ["id"] = Guid.NewGuid() }, cancellationToken: Ct);

        Assert.True(result.IsError);
        Assert.Equal("Job posting not found.", Text(result));
    }

    [Fact]
    public async Task Every_function_has_a_tool_name()
    {
        Assert.Equal(Enum.GetValues<McpFunction>().Order(), McpToolNames.Functions.Values.Order());
        await using var client = await ConnectAsync(Reading);
        Assert.Equal(Reading.Length, (await client.ListToolsAsync(cancellationToken: Ct)).Count);
    }

    private async Task<McpClient> ConnectAsync(McpFunction[] functions)
    {
        var created = await (await _api.Client.PostAsJsonAsync(
            "/api/tokens", new CreateApiTokenInput("Claude Code", ApiTokenScope.Capture, null, functions), SignedInApi.Json, Ct))
            .ReadAsync<CreatedApiToken>(Ct);
        var http = _api.Factory.CreateClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", created.Value);
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions { Endpoint = new Uri(http.BaseAddress!, "/mcp"), TransportMode = HttpTransportMode.StreamableHttp },
            http,
            ownsHttpClient: true);
        return await McpClient.CreateAsync(transport, cancellationToken: Ct);
    }

    private static async Task<CallToolResult> CallAsync(McpClient client, string tool, Dictionary<string, object?> arguments)
    {
        var result = await client.CallToolAsync(tool, arguments, cancellationToken: Ct);
        Assert.False(result.IsError == true, Text(result));
        return result;
    }

    private static string Text(CallToolResult result) => string.Concat(result.Content.OfType<TextContentBlock>().Select(c => c.Text));

    private static JsonElement Json(CallToolResult result) => JsonDocument.Parse(Text(result)).RootElement;

    private static Task<HttpResponseMessage> Post(HttpClient client, object body)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/mcp") { Content = JsonContent.Create(body) };
        request.Headers.Accept.ParseAdd("application/json");
        request.Headers.Accept.ParseAdd("text/event-stream");
        return client.SendAsync(request, Ct);
    }
}
