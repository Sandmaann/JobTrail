using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using JobTrail.Api.Auth;
using JobTrail.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;

namespace JobTrail.Api.Tests;

public sealed class AuthEndpointTests : IDisposable
{
    private const string Email = "alex@example.org";
    private const string Password = "correct horse battery";

    private readonly TempDataDirectory _data = new();
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public AuthEndpointTests()
    {
        _factory = new ApiFactory(_data.Path);
        _client = _factory.CreateClient();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Setup_is_required_on_a_fresh_installation()
    {
        var status = await _client.GetFromJsonAsync<SetupStatusResponse>("/api/setup/status", Ct);

        Assert.True(status!.SetupRequired);
    }

    [Fact]
    public async Task Setup_creates_the_user_signs_in_and_completes()
    {
        var response = await SetupAsync(Email, Password);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var status = await _client.GetFromJsonAsync<SetupStatusResponse>("/api/setup/status", Ct);
        Assert.False(status!.SetupRequired);
        var me = await _client.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me", Ct);
        Assert.Equal(Email, me!.Email);
    }

    [Fact]
    public async Task Setup_works_only_once()
    {
        await SetupAsync(Email, Password);

        var second = await SetupAsync("other@example.org", "another long password");

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal(AuthErrorCodes.SetupCompleted, await ErrorCodeAsync(second));
    }

    [Fact]
    public async Task Parallel_setup_requests_create_only_one_user()
    {
        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(i =>
            NewClient().PostAsJsonAsync("/api/setup", new SetupRequest($"user{i}@example.org", Password), Ct)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.NoContent);
        Assert.Equal(4, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Theory]
    [InlineData(Email, "too short")]
    [InlineData("not-an-email", Password)]
    [InlineData("", Password)]
    public async Task Setup_rejects_invalid_input(string email, string password)
    {
        var response = await SetupAsync(email, password);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var status = await _client.GetFromJsonAsync<SetupStatusResponse>("/api/setup/status", Ct);
        Assert.True(status!.SetupRequired);
    }

    [Fact]
    public async Task Login_with_correct_credentials_sets_a_secure_session_cookie()
    {
        await SetupAsync(Email, Password);
        var client = NewClient(handleCookies: false);

        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(Email, Password, RememberMe: false), Ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith(AuthServiceCollectionExtensions.CookieName + "=", StringComparison.Ordinal));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("expires=", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Remember_me_makes_the_cookie_persistent()
    {
        await SetupAsync(Email, Password);
        var client = NewClient(handleCookies: false);

        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(Email, Password, RememberMe: true), Ct);

        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith(AuthServiceCollectionExtensions.CookieName + "=", StringComparison.Ordinal));
        Assert.Contains("expires=", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Login_with_wrong_password_or_unknown_email_is_rejected_the_same_way()
    {
        await SetupAsync(Email, Password);
        var client = NewClient();

        var wrongPassword = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(Email, "wrong password!!", false), Ct);
        var unknownEmail = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("nobody@example.org", Password, false), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);
        Assert.Equal(AuthErrorCodes.InvalidCredentials, await ErrorCodeAsync(wrongPassword));
        Assert.Equal(AuthErrorCodes.InvalidCredentials, await ErrorCodeAsync(unknownEmail));
    }

    [Fact]
    public async Task Five_failed_logins_lock_the_account()
    {
        await SetupAsync(Email, Password);
        var client = NewClient();
        for (var i = 0; i < 5; i++)
        {
            await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(Email, "wrong password!!", false), Ct);
        }

        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(Email, Password, false), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(AuthErrorCodes.LockedOut, await ErrorCodeAsync(response));
    }

    [Fact]
    public async Task Protected_endpoints_return_401_without_a_session()
    {
        await SetupAsync(Email, Password);

        var response = await NewClient().GetAsync(new Uri("/api/auth/me", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Logout_ends_the_session()
    {
        await SetupAsync(Email, Password);

        var logout = await _client.PostAsync(new Uri("/api/auth/logout", UriKind.Relative), null, Ct);
        var me = await _client.GetAsync(new Uri("/api/auth/me", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
    }

    [Fact]
    public async Task Session_survives_a_restart()
    {
        await SetupAsync(Email, Password);
        var client = NewClient(handleCookies: false);
        var login = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(Email, Password, false), Ct);
        var cookie = login.Headers.GetValues("Set-Cookie").First().Split(';')[0];
        _client.Dispose();
        await _factory.DisposeAsync();

        using var restarted = new ApiFactory(_data.Path);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        request.Headers.Add("Cookie", cookie);
        var response = await restarted.CreateClient().SendAsync(request, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(File.Exists(Directory.GetFiles(Path.Combine(_data.Path, "keys")).Single()));
    }

    private Task<HttpResponseMessage> SetupAsync(string email, string password) =>
        _client.PostAsJsonAsync("/api/setup", new SetupRequest(email, password), Ct);

    private HttpClient NewClient(bool handleCookies = true) =>
        _factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = handleCookies });

    private static async Task<string?> ErrorCodeAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        return json.RootElement.TryGetProperty("code", out var code) ? code.GetString() : null;
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _data.Dispose();
    }
}
