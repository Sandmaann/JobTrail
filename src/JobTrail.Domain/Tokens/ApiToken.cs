using JobTrail.Domain.Common;

namespace JobTrail.Domain.Tokens;

/// <summary>What a personal API token may do.</summary>
public enum ApiTokenScope
{
    /// <summary>Only capture (preview, save, known check), e.g. for the browser extension.</summary>
    Capture,

    /// <summary>The whole API except token management and account endpoints, e.g. for an MCP server.</summary>
    Full,
}

/// <summary>
/// A personal API token. Only the SHA-256 hash of the token value is stored; the value itself is shown once on creation.
/// Revoked tokens stay as a record.
/// </summary>
public sealed class ApiToken : Entity
{
    public const int MaxNameLength = 100;

    public ApiToken(string name, ApiTokenScope scope, byte[] hash, DateTimeOffset createdAt, DateTimeOffset? expiresAt)
    {
        Name = Guard.Required(name, nameof(Name));
        if (Name.Length > MaxNameLength)
        {
            throw new DomainException(DomainErrorCodes.OutOfRange, $"Name must have at most {MaxNameLength} characters.");
        }

        if (expiresAt is { } expires && expires <= createdAt)
        {
            throw new DomainException(DomainErrorCodes.OutOfRange, "The expiry date must be in the future.");
        }

        Scope = Enum.IsDefined(scope) ? scope : throw new DomainException(DomainErrorCodes.OutOfRange, "Unknown scope.");
        Hash = hash;
        CreatedAt = createdAt;
        ExpiresAt = expiresAt;
    }

    private ApiToken()
    {
        Name = null!;
        Hash = null!;
    }

    public string Name { get; private set; }

    public ApiTokenScope Scope { get; private set; }

    public byte[] Hash { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Null means the token does not expire.</summary>
    public DateTimeOffset? ExpiresAt { get; private set; }

    public DateTimeOffset? LastUsedAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    /// <summary>MCP functions this token may use; empty means no access to the MCP server.</summary>
    public IReadOnlyList<McpFunction> McpFunctions { get; private set; } = [];

    public bool IsRevoked => RevokedAt is not null;

    public bool IsExpired(DateTimeOffset now) => ExpiresAt is { } expires && expires <= now;

    public bool IsActive(DateTimeOffset now) => !IsRevoked && !IsExpired(now);

    public void Revoke(DateTimeOffset now) => RevokedAt ??= now;

    /// <summary>Replaces the allowed MCP functions; duplicates are dropped, the order follows the function list.</summary>
    public void AllowMcpFunctions(IEnumerable<McpFunction> functions)
    {
        var set = (functions ?? []).ToHashSet();
        if (set.Any(f => !Enum.IsDefined(f)))
        {
            throw new DomainException(DomainErrorCodes.OutOfRange, "Unknown MCP function.");
        }

        if (IsRevoked && set.Count > 0)
        {
            throw new DomainException(DomainErrorCodes.OutOfRange, "A revoked token cannot get MCP functions.");
        }

        McpFunctions = [.. McpFunctionCatalog.All.Where(set.Contains)];
    }

    public bool MayUse(McpFunction function) => McpFunctions.Contains(function);

    /// <summary>Records a use; returns false when the last recorded use is recent enough to skip the update.</summary>
    public bool MarkUsed(DateTimeOffset now, TimeSpan resolution)
    {
        if (LastUsedAt is { } last && now - last < resolution)
        {
            return false;
        }

        LastUsedAt = now;
        return true;
    }
}
