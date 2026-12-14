using JobTrail.Application.Budgets;
using JobTrail.Domain.Budgets;
using Microsoft.AspNetCore.Http.HttpResults;

namespace JobTrail.Api.Budgets;

/// <summary>Today's daily limits of background AI work and the manual override; the worker does the work.</summary>
public static class BudgetEndpoints
{
    public static IEndpointRouteBuilder MapBudgetEndpoints(this IEndpointRouteBuilder app)
    {
        var budgets = app.MapGroup("/api/ai-budgets").WithTags("AI budgets");
        budgets.MapGet("/", GetAsync).WithName("GetAiBudgets");
        budgets.MapPost("/{kind}/more", AllowMoreAsync).WithName("AllowMoreAiCalls");
        budgets.MapPut("/{kind}/today-limit", SetTodayLimitAsync).WithName("SetTodayAiLimit");
        return app;
    }

    internal static async Task<Ok<AiBudgetsResponse>> GetAsync(IAiBudgetService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.GetAsync(cancellationToken));

    internal static async Task<Ok<AiBudgetsResponse>> AllowMoreAsync(
        AiBudgetKind kind, AllowMoreInput input, IAiBudgetService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.AllowMoreAsync(kind, input, cancellationToken));

    internal static async Task<Ok<AiBudgetsResponse>> SetTodayLimitAsync(
        AiBudgetKind kind, TodayLimitInput input, IAiBudgetService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.SetTodayLimitAsync(kind, input, cancellationToken));
}
