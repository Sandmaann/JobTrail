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
        ai.MapDelete("/log", DeleteLogAsync).WithName("DeleteAiLog");
        return app;
    }

    internal static Ok<AiStatus> GetStatus(IAiClient client) => TypedResults.Ok(client.GetStatus());

    /// <summary>Deletes all AI log entries.</summary>
    internal static async Task<NoContent> DeleteLogAsync(IAiLogService service, CancellationToken cancellationToken)
    {
        await service.DeleteAllAsync(cancellationToken);
        return TypedResults.NoContent();
    }
}
