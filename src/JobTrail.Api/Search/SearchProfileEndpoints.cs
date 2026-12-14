using JobTrail.Application.Search;
using Microsoft.AspNetCore.Http.HttpResults;

namespace JobTrail.Api.Search;

/// <summary>The search profile the worker searches, filters and scores with.</summary>
public static class SearchProfileEndpoints
{
    public static IEndpointRouteBuilder MapSearchProfileEndpoints(this IEndpointRouteBuilder app)
    {
        var profile = app.MapGroup("/api/search-profile").WithTags("SearchProfile")
            .ProducesProblem(StatusCodes.Status400BadRequest);
        profile.MapGet("/", GetAsync).WithName("GetSearchProfile");
        profile.MapPut("/", UpdateAsync).WithName("UpdateSearchProfile");
        return app;
    }

    internal static async Task<Ok<SearchProfileDto>> GetAsync(ISearchProfileService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.GetAsync(cancellationToken));

    internal static async Task<Ok<SearchProfileDto>> UpdateAsync(
        SearchProfileDto input, ISearchProfileService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.UpdateAsync(input, cancellationToken));
}
