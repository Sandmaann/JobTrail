using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using JobTrail.Application.Common;
using JobTrail.Application.Persistence;
using JobTrail.Domain.Tokens;
using Microsoft.EntityFrameworkCore;

namespace JobTrail.Application.Tokens;

/// <summary>A token as listed; never contains the token value.</summary>
public sealed record ApiTokenSummary(
    Guid Id,
    string Name,
    ApiTokenScope Scope,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ExpiresAt,
    DateTimeOffset? LastUsedAt,
    DateTimeOffset? RevokedAt,
    bool IsActive,
    IReadOnlyList<McpFunction> McpFunctions);

/// <summary>
/// A new token. <c>ExpiresAt</c> null means the token does not expire; <c>McpFunctions</c> null or empty means no
/// access to the MCP server.
/// </summary>
public sealed record CreateApiTokenInput(
    string Name, ApiTokenScope Scope, DateTimeOffset? ExpiresAt, IReadOnlyList<McpFunction>? McpFunctions = null);

/// <summary>The MCP functions a token may use; replaces the previous ones.</summary>
public sealed record McpFunctionsInput(IReadOnlyList<McpFunction> McpFunctions);

/// <summary>An MCP function with its kind, for the permission checkboxes.</summary>
public sealed record McpFunctionInfo(McpFunction Function, McpFunctionKind Kind);

/// <summary>The created token with its value; the value is shown exactly once.</summary>
public sealed record CreatedApiToken(ApiTokenSummary Token, string Value);

/// <summary>The token behind a valid token value.</summary>
public sealed record ValidatedApiToken(Guid Id, string Name, ApiTokenScope Scope, IReadOnlyList<McpFunction> McpFunctions);

/// <summary>Personal API tokens: create, list, revoke, and validate token values.</summary>
public interface IApiTokenService
{
    Task<IReadOnlyList<ApiTokenSummary>> ListAsync(CancellationToken cancellationToken);

    Task<CreatedApiToken> CreateAsync(CreateApiTokenInput input, CancellationToken cancellationToken);

    Task RevokeAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Replaces the MCP functions of an active or expired token; a revoked one can only lose them.</summary>
    Task<ApiTokenSummary> SetMcpFunctionsAsync(Guid id, McpFunctionsInput input, CancellationToken cancellationToken);

    /// <summary>All MCP functions with their kind, in display order.</summary>
    IReadOnlyList<McpFunctionInfo> ListMcpFunctions();

    /// <summary>Returns the active token for the value and records its use, or null for unknown, revoked or expired tokens.</summary>
    Task<ValidatedApiToken?> ValidateAsync(string value, CancellationToken cancellationToken);
}

internal sealed class ApiTokenService(IJobTrailDbContext db, TimeProvider time) : IApiTokenService
{
    /// <summary>Prefix of every token value, so leaked tokens are recognizable (secret scanning).</summary>
    public const string Prefix = "jt_";

    /// <summary>"Last used" is updated at most this often, to avoid a database write per request.</summary>
    private static readonly TimeSpan UsageResolution = TimeSpan.FromMinutes(1);

    public async Task<IReadOnlyList<ApiTokenSummary>> ListAsync(CancellationToken cancellationToken)
    {
        var tokens = await db.ApiTokens.AsNoTracking().ToListAsync(cancellationToken);
        var now = time.GetUtcNow();
        return tokens.OrderByDescending(t => t.CreatedAt).Select(t => Summary(t, now)).ToList();
    }

    public async Task<CreatedApiToken> CreateAsync(CreateApiTokenInput input, CancellationToken cancellationToken)
    {
        var value = Prefix + Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        var now = time.GetUtcNow();
        var token = new ApiToken(input.Name, input.Scope, Hash(value), now, input.ExpiresAt);
        token.AllowMcpFunctions(input.McpFunctions ?? []);
        db.ApiTokens.Add(token);
        await db.SaveChangesAsync(cancellationToken);
        return new CreatedApiToken(Summary(token, now), value);
    }

    public async Task RevokeAsync(Guid id, CancellationToken cancellationToken)
    {
        var token = await db.ApiTokens.FirstOrDefaultAsync(t => t.Id == id, cancellationToken)
            ?? throw new NotFoundException("API token");
        token.Revoke(time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<ApiTokenSummary> SetMcpFunctionsAsync(Guid id, McpFunctionsInput input, CancellationToken cancellationToken)
    {
        var token = await db.ApiTokens.FirstOrDefaultAsync(t => t.Id == id, cancellationToken)
            ?? throw new NotFoundException("API token");
        token.AllowMcpFunctions(input.McpFunctions ?? []);
        await db.SaveChangesAsync(cancellationToken);
        return Summary(token, time.GetUtcNow());
    }

    public IReadOnlyList<McpFunctionInfo> ListMcpFunctions() =>
        [.. McpFunctionCatalog.All.Select(f => new McpFunctionInfo(f, McpFunctionCatalog.KindOf(f)))];

    public async Task<ValidatedApiToken?> ValidateAsync(string value, CancellationToken cancellationToken)
    {
        if (!value.StartsWith(Prefix, StringComparison.Ordinal) || value.Length > 100)
        {
            return null;
        }

        // Lookup by hash: the stored hash reveals nothing about the value, so no constant-time comparison is needed.
        var hash = Hash(value);
        var token = await db.ApiTokens.FirstOrDefaultAsync(t => t.Hash == hash, cancellationToken);
        var now = time.GetUtcNow();
        if (token is null || !token.IsActive(now))
        {
            return null;
        }

        if (token.MarkUsed(now, UsageResolution))
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        return new ValidatedApiToken(token.Id, token.Name, token.Scope, token.McpFunctions);
    }

    internal static byte[] Hash(string value) => SHA256.HashData(Encoding.UTF8.GetBytes(value));

    private static ApiTokenSummary Summary(ApiToken t, DateTimeOffset now) =>
        new(t.Id, t.Name, t.Scope, t.CreatedAt, t.ExpiresAt, t.LastUsedAt, t.RevokedAt, t.IsActive(now), t.McpFunctions);
}
