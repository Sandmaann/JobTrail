using JobTrail.Application.Ai;
using Microsoft.AspNetCore.Http.HttpResults;

namespace JobTrail.Api.Ai;

/// <summary>Whether AI features are available, and housekeeping of the AI log.</summary>
public static class AiEndpoints
{
    public static IEndpointRouteBuilder MapAiEndpoints(this IEndpointRouteBuilder app)
    {
        var ai = app.MapGroup("/api/ai").WithTags("AI");
        ai.MapGet("/status", GetStatus).WithName("GetAiStatus");
        ai.MapGet("/log", ListLogAsync).WithName("ListAiLog").ProducesProblem(StatusCodes.Status400BadRequest);
        ai.MapGet("/log/{id:guid}", GetLogEntryAsync).WithName("GetAiLogEntry").ProducesProblem(StatusCodes.Status404NotFound);
        ai.MapDelete("/log", DeleteLogAsync).WithName("DeleteAiLog");
        return app;
    }

    internal static Ok<AiStatus> GetStatus(IAiClient client) => TypedResults.Ok(client.GetStatus());

    /// <summary>AI calls, newest first; filter by purpose, result and period (<c>from</c> inclusive, <c>to</c> exclusive).</summary>
    internal static async Task<Ok<AiLogPage>> ListLogAsync(
        IAiLogService service,
        CancellationToken cancellationToken,
        string? purpose = null,
        bool? succeeded = null,
        DateTimeOffset? from = null,
        DateTimeOffset? to = null,
        int page = 1,
        int pageSize = AiLogQuery.DefaultPageSize) =>
        TypedResults.Ok(await service.ListAsync(new AiLogQuery(purpose, succeeded, from, to, page, pageSize), cancellationToken));

    internal static async Task<Ok<AiLogEntry>> GetLogEntryAsync(Guid id, IAiLogService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.GetAsync(id, cancellationToken));

    /// <summary>Deletes all AI log entries.</summary>
    internal static async Task<NoContent> DeleteLogAsync(IAiLogService service, CancellationToken cancellationToken)
    {
        await service.DeleteAllAsync(cancellationToken);
        return TypedResults.NoContent();
    }
}
