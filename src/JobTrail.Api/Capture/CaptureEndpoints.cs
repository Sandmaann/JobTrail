using JobTrail.Api.Auth;
using JobTrail.Application.Capture;
using Microsoft.AspNetCore.Http.HttpResults;

namespace JobTrail.Api.Capture;

/// <summary>Capture of a posting from a link or pasted text: preview with AI, then save the reviewed result.</summary>
public static class CaptureEndpoints
{
    public static IEndpointRouteBuilder MapCaptureEndpoints(this IEndpointRouteBuilder app)
    {
        var capture = app.MapGroup("/api/capture").WithTags("Capture")
            .RequireAuthorization(ApiTokenDefaults.CapturePolicy)
            .ProducesProblem(StatusCodes.Status400BadRequest);
        capture.MapPost("/preview", PreviewAsync).WithName("PreviewCapture")
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status502BadGateway)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .ProducesProblem(StatusCodes.Status504GatewayTimeout);
        capture.MapPost("/", SaveAsync).WithName("SaveCapture");
        return app;
    }

    internal static async Task<Ok<CapturePreview>> PreviewAsync(
        CapturePreviewRequest request, ICaptureService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.PreviewAsync(request, cancellationToken));

    internal static async Task<Ok<CaptureResult>> SaveAsync(
        CaptureRequest request, ICaptureService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.SaveAsync(request, cancellationToken));
}
