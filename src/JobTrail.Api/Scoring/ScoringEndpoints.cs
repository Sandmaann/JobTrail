using JobTrail.Application.Scoring;
using Microsoft.AspNetCore.Http.HttpResults;

namespace JobTrail.Api.Scoring;

/// <summary>Today's AI scoring budget and the manual override; the worker scores.</summary>
public static class ScoringEndpoints
{
    public static IEndpointRouteBuilder MapScoringEndpoints(this IEndpointRouteBuilder app)
    {
        var scoring = app.MapGroup("/api/scoring").WithTags("Scoring");
        scoring.MapGet("/", GetStatusAsync).WithName("GetScoringStatus");
        scoring.MapPost("/more", ScoreMoreAsync).WithName("ScoreMorePostings");
        scoring.MapPut("/today-limit", SetTodayLimitAsync).WithName("SetTodayScoringLimit");
        return app;
    }

    internal static async Task<Ok<ScoringStatus>> GetStatusAsync(IScoringService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.GetStatusAsync(cancellationToken));

    internal static async Task<Ok<ScoringStatus>> ScoreMoreAsync(ScoreMoreInput input, IScoringService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.ScoreMoreAsync(input, cancellationToken));

    internal static async Task<Ok<ScoringStatus>> SetTodayLimitAsync(TodayLimitInput input, IScoringService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.SetTodayLimitAsync(input, cancellationToken));
}
