using JobTrail.Application.CoverLetters;
using Microsoft.AspNetCore.Http.HttpResults;

namespace JobTrail.Api.CoverLetters;

/// <summary>The cover letter of an application: AI draft, editing by hand.</summary>
public static class CoverLetterEndpoints
{
    public static IEndpointRouteBuilder MapCoverLetterEndpoints(this IEndpointRouteBuilder app)
    {
        var letter = app.MapGroup("/api/applications/{id:guid}/cover-letter").WithTags("CoverLetters")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);
        letter.MapGet("/", GetAsync).WithName("GetCoverLetter");
        letter.MapPut("/", UpdateAsync).WithName("UpdateCoverLetter");
        letter.MapPost("/draft", DraftAsync).WithName("DraftCoverLetter")
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status502BadGateway)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .ProducesProblem(StatusCodes.Status504GatewayTimeout);
        return app;
    }

    internal static async Task<Ok<CoverLetterResponse>> GetAsync(
        Guid id, ICoverLetterService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.GetAsync(id, cancellationToken));

    internal static async Task<Ok<CoverLetterResponse>> UpdateAsync(
        Guid id, CoverLetterInput input, ICoverLetterService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.UpdateAsync(id, input, cancellationToken));

    /// <summary>Writes a new draft with the AI, replacing the current text (409 without a CV in the settings).</summary>
    internal static async Task<Ok<CoverLetterResponse>> DraftAsync(
        Guid id, CoverLetterDraftInput input, ICoverLetterService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.DraftAsync(id, input, cancellationToken));
}
