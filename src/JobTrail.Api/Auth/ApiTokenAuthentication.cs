using System.Collections.Concurrent;
using System.Security.Claims;
using System.Text.Encodings.Web;
using JobTrail.Application.Tokens;
using JobTrail.Domain.Tokens;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace JobTrail.Api.Auth;

/// <summary>Names of the token authentication scheme, its claims and the authorization policies.</summary>
public static class ApiTokenDefaults
{
    /// <summary>Authenticates <c>Authorization: Bearer jt_…</c>.</summary>
    public const string Scheme = "ApiToken";

    /// <summary>Picks the token scheme when a bearer header is present, otherwise the session cookie.</summary>
    public const string SelectorScheme = "TokenOrCookie";

    public const string ScopeClaim = "jobtrail:token_scope";
    public const string TokenIdClaim = "jobtrail:token_id";

    /// <summary>One claim per MCP function the token may use.</summary>
    public const string McpFunctionClaim = "jobtrail:mcp_function";

    /// <summary>Signed-in session or any token (capture endpoints).</summary>
    public const string CapturePolicy = "Capture";

    /// <summary>Signed-in session only (token management, account).</summary>
    public const string SessionPolicy = "Session";
}

/// <summary>Validates personal API tokens. Failed attempts are limited per client address.</summary>
internal sealed partial class ApiTokenAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory loggerFactory,
    UrlEncoder encoder,
    IApiTokenService tokens,
    FailedTokenAttempts failedAttempts)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, loggerFactory, encoder)
{
    private const string BearerPrefix = "Bearer ";
    private static readonly object BlockedKey = new();

    internal static bool HasBearerToken(HttpRequest request) =>
        request.Headers.Authorization.ToString().StartsWith(BearerPrefix, StringComparison.OrdinalIgnoreCase);

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith(BearerPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return AuthenticateResult.NoResult();
        }

        var client = Context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        if (failedAttempts.IsBlocked(client))
        {
            Context.Items[BlockedKey] = true;
            LogBlocked(Logger);
            return AuthenticateResult.Fail("Too many failed token attempts.");
        }

        var token = await tokens.ValidateAsync(header[BearerPrefix.Length..].Trim(), Context.RequestAborted);
        if (token is null)
        {
            failedAttempts.RecordFailure(client);
            LogRejected(Logger);
            return AuthenticateResult.Fail("Invalid, revoked or expired token.");
        }

        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.Name, token.Name),
                new Claim(ApiTokenDefaults.TokenIdClaim, token.Id.ToString()),
                new Claim(ApiTokenDefaults.ScopeClaim, token.Scope.ToString()),
                .. token.McpFunctions.Select(f => new Claim(ApiTokenDefaults.McpFunctionClaim, f.ToString())),
            ],
            ApiTokenDefaults.Scheme);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), ApiTokenDefaults.Scheme));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        if (Context.Items.ContainsKey(BlockedKey))
        {
            Response.StatusCode = StatusCodes.Status429TooManyRequests;
            Response.Headers.RetryAfter = ((int)FailedTokenAttempts.Window.TotalSeconds).ToString(System.Globalization.CultureInfo.InvariantCulture);
            return Task.CompletedTask;
        }

        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers.WWWAuthenticate = "Bearer";
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "API token rejected")]
    private static partial void LogRejected(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "API token attempt blocked after too many failures")]
    private static partial void LogBlocked(ILogger logger);
}

/// <summary>
/// Counts failed token attempts per client address in memory; after <see cref="MaxFailures"/> failures within
/// <see cref="Window"/> the address is blocked until the window ends.
/// </summary>
internal sealed class FailedTokenAttempts(TimeProvider time)
{
    public const int MaxFailures = 10;
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(5);

    private readonly ConcurrentDictionary<string, (int Count, DateTimeOffset Start)> _failures = new();

    public bool IsBlocked(string client) =>
        _failures.TryGetValue(client, out var entry) && entry.Count >= MaxFailures && time.GetUtcNow() - entry.Start < Window;

    public void RecordFailure(string client)
    {
        var now = time.GetUtcNow();
        if (_failures.Count > 1000)
        {
            foreach (var expired in _failures.Where(e => now - e.Value.Start >= Window))
            {
                _failures.TryRemove(expired);
            }
        }

        _failures.AddOrUpdate(
            client,
            _ => (1, now),
            (_, e) => now - e.Start >= Window ? (1, now) : (e.Count + 1, e.Start));
    }
}

internal static class ApiTokenScopes
{
    /// <summary>A session, or a token with full scope.</summary>
    public static bool IsSessionOrFullToken(ClaimsPrincipal user) =>
        user.FindFirst(ApiTokenDefaults.ScopeClaim) is not { } scope || scope.Value == nameof(ApiTokenScope.Full);
}
