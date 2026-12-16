using JobTrail.Application.Replies;
using Microsoft.AspNetCore.Http.HttpResults;

namespace JobTrail.Api.Replies;

/// <summary>Replies to incoming messages of an application: AI draft.</summary>
public static class ReplyEndpoints
{
    public static IEndpointRouteBuilder MapReplyEndpoints(this IEndpointRouteBuilder app)
    {
        var replies = app.MapGroup("/api/applications/{id:guid}").WithTags("Replies")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);
        replies.MapPost("/reply-draft", DraftAsync).WithName("DraftReply")
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status502BadGateway)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .ProducesProblem(StatusCodes.Status504GatewayTimeout);
        return app;
    }

    /// <summary>Drafts a reply to an incoming message with suggestions for the history; stores nothing.</summary>
    internal static async Task<Ok<ReplyDraftResponse>> DraftAsync(
        Guid id, ReplyDraftInput input, IReplyDraftService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.DraftAsync(id, input, cancellationToken));
}
