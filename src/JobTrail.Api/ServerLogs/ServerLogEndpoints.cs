using JobTrail.Application.ServerLogs;
using JobTrail.Domain.ServerLogs;
using Microsoft.AspNetCore.Http.HttpResults;

namespace JobTrail.Api.ServerLogs;

/// <summary>Warnings and errors of the app and the worker.</summary>
public static class ServerLogEndpoints
{
    public static IEndpointRouteBuilder MapServerLogEndpoints(this IEndpointRouteBuilder app)
    {
        var log = app.MapGroup("/api/server-log").WithTags("ServerLog");
        log.MapGet("/", ListAsync).WithName("ListServerLog").ProducesProblem(StatusCodes.Status400BadRequest);
        log.MapDelete("/", DeleteAllAsync).WithName("DeleteServerLog");
        return app;
    }

    /// <summary>Entries, newest first; filter by minimum level, source and category.</summary>
    internal static async Task<Ok<ServerLogPage>> ListAsync(
        IServerLogService service,
        CancellationToken cancellationToken,
        ServerLogLevel? minLevel = null,
        ServerLogSource? source = null,
        string? category = null,
        int page = 1,
        int pageSize = ServerLogQuery.DefaultPageSize) =>
        TypedResults.Ok(await service.ListAsync(new ServerLogQuery(minLevel, source, category, page, pageSize), cancellationToken));

    /// <summary>Deletes all server log entries.</summary>
    internal static async Task<NoContent> DeleteAllAsync(IServerLogService service, CancellationToken cancellationToken)
    {
        await service.DeleteAllAsync(cancellationToken);
        return TypedResults.NoContent();
    }
}
