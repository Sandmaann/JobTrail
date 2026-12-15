using JobTrail.Application.CoverLetters;
using Microsoft.AspNetCore.Http.HttpResults;

namespace JobTrail.Api.CoverLetters;

/// <summary>CV, guidance and sample letter the AI writes cover letters from.</summary>
public static class CoverLetterProfileEndpoints
{
    public static IEndpointRouteBuilder MapCoverLetterProfileEndpoints(this IEndpointRouteBuilder app)
    {
        var profile = app.MapGroup("/api/cover-letter-profile").WithTags("CoverLetterProfile")
            .ProducesProblem(StatusCodes.Status400BadRequest);
        profile.MapGet("/", GetAsync).WithName("GetCoverLetterProfile");
        profile.MapPut("/", UpdateAsync).WithName("UpdateCoverLetterProfile");
        return app;
    }

    internal static async Task<Ok<CoverLetterProfileDto>> GetAsync(
        ICoverLetterProfileService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.GetAsync(cancellationToken));

    internal static async Task<Ok<CoverLetterProfileDto>> UpdateAsync(
        CoverLetterProfileDto input, ICoverLetterProfileService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.UpdateAsync(input, cancellationToken));
}
