using JobTrail.Application.Calendar;
using Microsoft.AspNetCore.Http.HttpResults;

namespace JobTrail.Api.Calendar;

/// <summary>Due next steps and history entries by date, for the calendar on the overview.</summary>
public static class CalendarEndpoints
{
    public static IEndpointRouteBuilder MapCalendarEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGroup("/api/calendar").WithTags("Calendar")
            .MapGet("/", ListCalendarAsync).WithName("ListCalendar")
            .ProducesProblem(StatusCodes.Status400BadRequest);
        return app;
    }

    /// <summary>Entries of active applications from <c>from</c> to <c>to</c> (both inclusive, at most 62 days), ordered by date.</summary>
    internal static async Task<Ok<IReadOnlyList<CalendarEntry>>> ListCalendarAsync(
        ICalendarService service,
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.ListAsync(from, to, cancellationToken));
}
