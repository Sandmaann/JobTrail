using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using JobTrail.Api.Tests.Infrastructure;
using JobTrail.Application.Activity;
using JobTrail.Application.Tokens;
using JobTrail.Domain.Activity;
using JobTrail.Domain.Tokens;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace JobTrail.Api.Tests.Tokens;

public sealed class ApiTokenEndpointTests : IAsyncLifetime
{
    private readonly TempDataDirectory _data = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 11, 8, 0, 0, TimeSpan.Zero));
    private ApiFactory _factory = null!;
    private HttpClient _session = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _factory = new ApiFactory(_data.Path, builder => builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(_time)));
        _session = _factory.CreateClient();
        var setup = await _session.PostAsJsonAsync("/api/setup/", new { email = "alex@example.org", password = "correct horse battery" }, Ct);
        setup.EnsureSuccessStatusCode();
    }

    public async ValueTask DisposeAsync()
    {
        _session.Dispose();
        await _factory.DisposeAsync();
        _data.Dispose();
    }

    [Fact]
    public async Task Created_token_is_shown_once_and_listed_without_value()
    {
        var created = await CreateAsync("Firefox", ApiTokenScope.Capture, _time.GetUtcNow().AddYears(1));

        Assert.StartsWith("jt_", created.Value, StringComparison.Ordinal);
        Assert.True(created.Value.Length > 40);
        var listed = Assert.Single(await ListAsync());
        Assert.Equal(("Firefox", ApiTokenScope.Capture, true), (listed.Name, listed.Scope, listed.IsActive));
        Assert.DoesNotContain(created.Value, await _session.GetStringAsync("/api/tokens", Ct), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Capture_token_reaches_capture_endpoints_only()
    {
        using var client = BearerClient((await CreateAsync("Firefox", ApiTokenScope.Capture)).Value);

        var capture = await client.PostAsJsonAsync("/api/capture/", new { }, Ct);
        var known = await client.GetAsync("/api/capture/known?url=https%3A%2F%2Fjobs.example.com%2F1", Ct);
        var companies = await client.GetAsync("/api/companies", Ct);

        Assert.Equal(HttpStatusCode.BadRequest, capture.StatusCode); // authorized; the empty body is rejected
        Assert.Equal(HttpStatusCode.OK, known.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, companies.StatusCode);
    }

    [Fact]
    public async Task Full_token_reaches_the_api_but_not_token_management()
    {
        using var client = BearerClient((await CreateAsync("MCP", ApiTokenScope.Full)).Value);

        var companies = await client.GetAsync("/api/companies", Ct);
        var list = await client.GetAsync("/api/tokens", Ct);
        var create = await client.PostAsJsonAsync("/api/tokens", new CreateApiTokenInput("Other", ApiTokenScope.Full, null), SignedInApi.Json, Ct);

        Assert.Equal(HttpStatusCode.OK, companies.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, create.StatusCode);
        Assert.Single(await ListAsync());
    }

    [Fact]
    public async Task Use_is_recorded_as_last_used()
    {
        using var client = BearerClient((await CreateAsync("MCP", ApiTokenScope.Full)).Value);

        (await client.GetAsync("/api/companies", Ct)).EnsureSuccessStatusCode();

        Assert.Equal(_time.GetUtcNow(), Assert.Single(await ListAsync()).LastUsedAt);
    }

    [Fact]
    public async Task Revoked_token_is_rejected_and_stays_listed()
    {
        var created = await CreateAsync("MCP", ApiTokenScope.Full);
        using var client = BearerClient(created.Value);
        (await client.GetAsync("/api/companies", Ct)).EnsureSuccessStatusCode();

        var revoke = await _session.PostAsync($"/api/tokens/{created.Token.Id}/revoke", null, Ct);
        var after = await client.GetAsync("/api/companies", Ct);

        Assert.Equal(HttpStatusCode.NoContent, revoke.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, after.StatusCode);
        var listed = Assert.Single(await ListAsync());
        Assert.Equal((false, _time.GetUtcNow()), (listed.IsActive, listed.RevokedAt));
    }

    [Fact]
    public async Task Expired_token_is_rejected()
    {
        using var client = BearerClient((await CreateAsync("MCP", ApiTokenScope.Full, _time.GetUtcNow().AddDays(1))).Value);
        (await client.GetAsync("/api/companies", Ct)).EnsureSuccessStatusCode();

        _time.Advance(TimeSpan.FromDays(2));

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/companies", Ct)).StatusCode);
        Assert.False(Assert.Single(await ListAsync()).IsActive);
    }

    [Fact]
    public async Task Unknown_token_gets_401_with_bearer_challenge()
    {
        using var client = BearerClient("jt_unknown");

        var response = await client.GetAsync("/api/companies", Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Bearer", response.Headers.WwwAuthenticate.ToString());
    }

    [Fact]
    public async Task Too_many_failed_attempts_block_token_authentication()
    {
        var created = await CreateAsync("MCP", ApiTokenScope.Full);
        using var wrong = BearerClient("jt_wrong");
        using var right = BearerClient(created.Value);
        for (var i = 0; i < 10; i++)
        {
            await wrong.GetAsync("/api/companies", Ct);
        }

        var blocked = await right.GetAsync("/api/companies", Ct);
        _time.Advance(TimeSpan.FromMinutes(6));
        var afterWindow = await right.GetAsync("/api/companies", Ct);

        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.Equal(HttpStatusCode.OK, afterWindow.StatusCode);
    }

    [Fact]
    public async Task Token_management_needs_a_session()
    {
        using var anonymous = _factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/tokens", Ct)).StatusCode);
    }

    [Fact]
    public async Task Invalid_input_is_rejected()
    {
        var noName = await _session.PostAsJsonAsync("/api/tokens", new CreateApiTokenInput(" ", ApiTokenScope.Full, null), SignedInApi.Json, Ct);
        var past = await _session.PostAsJsonAsync("/api/tokens", new CreateApiTokenInput("Old", ApiTokenScope.Full, _time.GetUtcNow().AddDays(-1)), SignedInApi.Json, Ct);
        var unknown = await _session.PostAsync($"/api/tokens/{Guid.NewGuid()}/revoke", null, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, noName.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, past.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Fact]
    public async Task Creating_and_revoking_are_recorded_without_the_value()
    {
        var created = await CreateAsync("Firefox", ApiTokenScope.Capture);
        using var client = BearerClient(created.Value);
        await client.PostAsJsonAsync("/api/capture/", new { }, Ct);
        await _session.PostAsync($"/api/tokens/{created.Token.Id}/revoke", null, Ct);

        var response = await _session.GetAsync("/api/activity?area=ApiToken", Ct);
        var page = await response.ReadAsync<ActivityPage>(Ct);

        Assert.Equal([ActivityAction.Revoked, ActivityAction.Created], page.Items.Select(i => i.Action));
        Assert.All(page.Items, i => Assert.Equal("Firefox", i.DisplayName));
        Assert.DoesNotContain(created.Value, await response.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Mcp_functions_are_off_by_default_and_can_be_set_and_changed()
    {
        var plain = await CreateAsync("Firefox", ApiTokenScope.Capture);
        var withMcp = await (await _session.PostAsJsonAsync(
            "/api/tokens",
            new CreateApiTokenInput("Claude Code", ApiTokenScope.Full, null, [McpFunction.GetPosting, McpFunction.SearchPostings, McpFunction.GetPosting]),
            SignedInApi.Json,
            Ct)).ReadAsync<CreatedApiToken>(Ct);

        Assert.Empty(plain.Token.McpFunctions);
        Assert.Equal([McpFunction.SearchPostings, McpFunction.GetPosting], withMcp.Token.McpFunctions);

        var changed = await (await _session.PutAsJsonAsync(
            $"/api/tokens/{withMcp.Token.Id}/mcp-functions", new McpFunctionsInput([McpFunction.AddHistoryEntry]), SignedInApi.Json, Ct))
            .ReadAsync<ApiTokenSummary>(Ct);

        Assert.Equal([McpFunction.AddHistoryEntry], changed.McpFunctions);
        Assert.Equal([McpFunction.AddHistoryEntry], (await ListAsync()).Single(t => t.Id == withMcp.Token.Id).McpFunctions);
        var page = await (await _session.GetAsync("/api/activity?area=ApiToken", Ct)).ReadAsync<ActivityPage>(Ct);
        var entry = page.Items.First(i => i.Action == ActivityAction.Changed);
        Assert.Equal([new ActivityChange("McpFunctions", "SearchPostings, GetPosting", "AddHistoryEntry")], entry.Changes);
    }

    [Fact]
    public async Task Mcp_function_list_has_reading_and_writing_functions()
    {
        var functions = await (await _session.GetAsync("/api/tokens/mcp-functions", Ct)).ReadAsync<List<McpFunctionInfo>>(Ct);

        Assert.Equal(Enum.GetValues<McpFunction>(), functions.Select(f => f.Function));
        Assert.Contains(new McpFunctionInfo(McpFunction.GetPosting, McpFunctionKind.Read), functions);
        Assert.Contains(new McpFunctionInfo(McpFunction.AddHistoryEntry, McpFunctionKind.Write), functions);
    }

    [Fact]
    public async Task Revoked_tokens_get_no_mcp_functions_and_tokens_cannot_change_their_own()
    {
        var created = await CreateAsync("Claude Code", ApiTokenScope.Full);
        using var client = BearerClient(created.Value);
        var url = $"/api/tokens/{created.Token.Id}/mcp-functions";
        var input = new McpFunctionsInput([McpFunction.GetPosting]);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PutAsJsonAsync(url, input, SignedInApi.Json, Ct)).StatusCode);
        await _session.PostAsync($"/api/tokens/{created.Token.Id}/revoke", null, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, (await _session.PutAsJsonAsync(url, input, SignedInApi.Json, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _session.PutAsJsonAsync($"/api/tokens/{Guid.NewGuid()}/mcp-functions", input, SignedInApi.Json, Ct)).StatusCode);
    }

    private HttpClient BearerClient(string token)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private async Task<CreatedApiToken> CreateAsync(string name, ApiTokenScope scope, DateTimeOffset? expiresAt = null)
    {
        var response = await _session.PostAsJsonAsync("/api/tokens", new CreateApiTokenInput(name, scope, expiresAt), SignedInApi.Json, Ct);
        return await response.ReadAsync<CreatedApiToken>(Ct);
    }

    private async Task<IReadOnlyList<ApiTokenSummary>> ListAsync() =>
        await (await _session.GetAsync("/api/tokens", Ct)).ReadAsync<List<ApiTokenSummary>>(Ct);
}
