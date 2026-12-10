using JobTrail.Application.Activity;
using JobTrail.Domain.Activity;
using Microsoft.AspNetCore.Http.HttpResults;

namespace JobTrail.Api.Activity;

/// <summary>The activity history: everything done in the app.</summary>
public static class ActivityEndpoints
{
    public static IEndpointRouteBuilder MapActivityEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGroup("/api/activity").WithTags("Activity")
            .MapGet("/", ListActivityAsync).WithName("ListActivity")
            .ProducesProblem(StatusCodes.Status400BadRequest);
        return app;
    }

    /// <summary>
    /// Entries newest first; filter by area, action, application, company, period (<c>from</c> inclusive, <c>to</c>
    /// exclusive) and text in the name or the changed values.
    /// </summary>
    internal static async Task<Ok<ActivityPage>> ListActivityAsync(
        IActivityService service,
        CancellationToken cancellationToken,
        ActivityArea? area = null,
        ActivityAction? action = null,
        Guid? applicationId = null,
        Guid? companyId = null,
        DateTimeOffset? from = null,
        DateTimeOffset? to = null,
        string? search = null,
        int page = 1,
        int pageSize = ActivityQuery.DefaultPageSize) =>
        TypedResults.Ok(await service.ListAsync(
            new ActivityQuery(area, action, applicationId, companyId, from, to, search, page, pageSize), cancellationToken));
}
