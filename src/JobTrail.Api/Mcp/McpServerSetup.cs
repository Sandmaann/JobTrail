using System.Security.Claims;
using JobTrail.Api.Auth;
using JobTrail.Application.Common;
using JobTrail.Domain.Common;
using ModelContextProtocol.Protocol;

namespace JobTrail.Api.Mcp;

/// <summary>
/// The MCP server at <c>/mcp</c> (Streamable HTTP, stateless). Only personal API tokens get in; each token sees and
/// calls only the functions allowed for it.
/// </summary>
public static partial class McpServerSetup
{
    public const string Path = "/mcp";
    public const string Policy = "Mcp";

    public static IServiceCollection AddJobTrailMcpServer(this IServiceCollection services)
    {
        services.AddAuthorizationBuilder().AddPolicy(Policy, policy => policy
            .AddAuthenticationSchemes(ApiTokenDefaults.Scheme)
            .RequireAuthenticatedUser()
            .RequireClaim(ApiTokenDefaults.TokenIdClaim));
        services.AddMcpServer(options => options.ServerInfo = new Implementation { Name = "JobTrail", Version = "1.0" })
            .WithHttpTransport(options => options.Stateless = true)
            .WithTools<McpReadTools>()
            .WithTools<McpWriteTools>()
            .WithRequestFilters(filters =>
            {
                filters.AddListToolsFilter(next => async (context, cancellationToken) =>
                {
                    var result = await next(context, cancellationToken);
                    result.Tools = [.. result.Tools.Where(tool => IsAllowed(context.User, tool.Name))];
                    return result;
                });
                filters.AddCallToolFilter(next => async (context, cancellationToken) =>
                {
                    var name = context.Params?.Name ?? string.Empty;
                    var logger = context.Services!.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(McpServerSetup));
                    var token = context.User?.Identity?.Name ?? "unknown";
                    if (!IsAllowed(context.User, name))
                    {
                        LogDenied(logger, name, token);
                        return Error($"This token may not use '{name}'. Allow it in JobTrail under Einstellungen → API-Tokens → MCP-Rechte.");
                    }

                    LogCalled(logger, name, token);
                    try
                    {
                        return await next(context, cancellationToken);
                    }
                    catch (NotFoundException e)
                    {
                        return Error($"{e.Entity} not found.");
                    }
                    catch (Exception e) when (e is DomainException or ConflictException or UnprocessableException)
                    {
                        return Error(e.Message);
                    }
                });
            });
        return services;
    }

    public static IEndpointRouteBuilder MapJobTrailMcpServer(this IEndpointRouteBuilder app)
    {
        app.MapMcp(Path).RequireAuthorization(Policy).ExcludeFromDescription();
        return app;
    }

    /// <summary>True when the tool exists and the token behind <paramref name="user"/> may use its function.</summary>
    internal static bool IsAllowed(ClaimsPrincipal? user, string toolName) =>
        McpToolNames.Functions.TryGetValue(toolName, out var function)
        && user?.HasClaim(ApiTokenDefaults.McpFunctionClaim, function.ToString()) == true;

    private static CallToolResult Error(string message) => new()
    {
        IsError = true,
        Content = [new TextContentBlock { Text = message }],
    };

    [LoggerMessage(Level = LogLevel.Information, Message = "MCP function {Tool} called by token {Token}")]
    private static partial void LogCalled(ILogger logger, string tool, string token);

    [LoggerMessage(Level = LogLevel.Warning, Message = "MCP function {Tool} denied for token {Token}")]
    private static partial void LogDenied(ILogger logger, string tool, string token);
}
