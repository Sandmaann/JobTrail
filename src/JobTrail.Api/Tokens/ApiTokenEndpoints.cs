using JobTrail.Api.Auth;
using JobTrail.Application.Tokens;
using Microsoft.AspNetCore.Http.HttpResults;

namespace JobTrail.Api.Tokens;

/// <summary>Personal API tokens. Only reachable with the session cookie: a token cannot create or revoke tokens.</summary>
public static class ApiTokenEndpoints
{
    public static IEndpointRouteBuilder MapApiTokenEndpoints(this IEndpointRouteBuilder app)
    {
        var tokens = app.MapGroup("/api/tokens").WithTags("ApiTokens")
            .RequireAuthorization(ApiTokenDefaults.SessionPolicy)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);
        tokens.MapGet("/", ListAsync).WithName("ListApiTokens");
        tokens.MapPost("/", CreateAsync).WithName("CreateApiToken");
        tokens.MapPost("/{id:guid}/revoke", RevokeAsync).WithName("RevokeApiToken");
        tokens.MapPut("/{id:guid}/mcp-functions", SetMcpFunctionsAsync).WithName("SetApiTokenMcpFunctions");
        tokens.MapGet("/mcp-functions", ListMcpFunctions).WithName("ListMcpFunctions");
        return app;
    }

    internal static async Task<Ok<IReadOnlyList<ApiTokenSummary>>> ListAsync(IApiTokenService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.ListAsync(cancellationToken));

    internal static async Task<Ok<CreatedApiToken>> CreateAsync(CreateApiTokenInput input, IApiTokenService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.CreateAsync(input, cancellationToken));

    internal static async Task<Ok<ApiTokenSummary>> SetMcpFunctionsAsync(
        Guid id, McpFunctionsInput input, IApiTokenService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.SetMcpFunctionsAsync(id, input, cancellationToken));

    internal static Ok<IReadOnlyList<McpFunctionInfo>> ListMcpFunctions(IApiTokenService service) =>
        TypedResults.Ok(service.ListMcpFunctions());

    internal static async Task<NoContent> RevokeAsync(Guid id, IApiTokenService service, CancellationToken cancellationToken)
    {
        await service.RevokeAsync(id, cancellationToken);
        return TypedResults.NoContent();
    }
}
