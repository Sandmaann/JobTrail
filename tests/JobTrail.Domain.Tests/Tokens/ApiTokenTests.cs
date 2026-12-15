using JobTrail.Domain.Common;
using JobTrail.Domain.Tokens;

namespace JobTrail.Domain.Tests.Tokens;

public sealed class ApiTokenTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 8, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Name_is_required(string name) =>
        Assert.Equal(DomainErrorCodes.Required, Assert.Throws<DomainException>(() => Create(name)).Code);

    [Fact]
    public void Expiry_must_be_in_the_future() =>
        Assert.Equal(DomainErrorCodes.OutOfRange, Assert.Throws<DomainException>(() => Create(expiresAt: Now)).Code);

    [Fact]
    public void Token_is_inactive_when_expired_or_revoked()
    {
        var expiring = Create(expiresAt: Now.AddDays(1));
        var revoked = Create();
        revoked.Revoke(Now);

        Assert.True(expiring.IsActive(Now));
        Assert.False(expiring.IsActive(Now.AddDays(1)));
        Assert.False(revoked.IsActive(Now));
        Assert.True(Create().IsActive(Now.AddYears(10)));
    }

    [Fact]
    public void Revoking_twice_keeps_the_first_date()
    {
        var token = Create();
        token.Revoke(Now);
        token.Revoke(Now.AddDays(1));

        Assert.Equal(Now, token.RevokedAt);
    }

    [Fact]
    public void Use_is_recorded_at_most_once_per_resolution()
    {
        var token = Create();

        Assert.True(token.MarkUsed(Now, TimeSpan.FromMinutes(1)));
        Assert.False(token.MarkUsed(Now.AddSeconds(30), TimeSpan.FromMinutes(1)));
        Assert.True(token.MarkUsed(Now.AddMinutes(1), TimeSpan.FromMinutes(1)));
        Assert.Equal(Now.AddMinutes(1), token.LastUsedAt);
    }

    [Fact]
    public void Mcp_functions_are_none_by_default_and_kept_in_list_order()
    {
        var token = Create();
        Assert.Empty(token.McpFunctions);
        Assert.False(token.MayUse(McpFunction.GetPosting));

        token.AllowMcpFunctions([McpFunction.CapturePosting, McpFunction.GetPosting, McpFunction.CapturePosting]);

        Assert.Equal([McpFunction.GetPosting, McpFunction.CapturePosting], token.McpFunctions);
        Assert.True(token.MayUse(McpFunction.GetPosting));
        Assert.False(token.MayUse(McpFunction.SearchPostings));
    }

    [Fact]
    public void Unknown_mcp_functions_and_functions_for_revoked_tokens_are_rejected()
    {
        var token = Create();
        Assert.Throws<DomainException>(() => token.AllowMcpFunctions([(McpFunction)99]));

        token.AllowMcpFunctions([McpFunction.GetPosting]);
        token.Revoke(Now);

        Assert.Throws<DomainException>(() => token.AllowMcpFunctions([McpFunction.GetPosting]));
        token.AllowMcpFunctions([]);
        Assert.Empty(token.McpFunctions);
    }

    [Fact]
    public void Every_mcp_function_has_a_kind()
    {
        Assert.Equal(McpFunctionKind.Read, McpFunctionCatalog.KindOf(McpFunction.SearchPostings));
        Assert.Equal(McpFunctionKind.Write, McpFunctionCatalog.KindOf(McpFunction.CapturePosting));
        Assert.Equal(Enum.GetValues<McpFunction>(), McpFunctionCatalog.All);
    }

    private static ApiToken Create(string name = "Firefox", DateTimeOffset? expiresAt = null) =>
        new(name, ApiTokenScope.Capture, new byte[32], Now, expiresAt);
}
