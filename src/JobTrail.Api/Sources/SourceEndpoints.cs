using JobTrail.Application.Sources;
using Microsoft.AspNetCore.Http.HttpResults;

namespace JobTrail.Api.Sources;

/// <summary>Status of the job sources fetched by the worker.</summary>
public static class SourceEndpoints
{
    public static IEndpointRouteBuilder MapSourceEndpoints(this IEndpointRouteBuilder app)
    {
        var sources = app.MapGroup("/api/sources").WithTags("Sources");
        sources.MapGet("/runs", ListRunsAsync).WithName("ListFetchRuns");
        return app;
    }

    internal static async Task<Ok<IReadOnlyList<FetchRunSummary>>> ListRunsAsync(IPostingFetcher fetcher, CancellationToken cancellationToken) =>
        TypedResults.Ok(await fetcher.LatestRunsAsync(cancellationToken));
}
