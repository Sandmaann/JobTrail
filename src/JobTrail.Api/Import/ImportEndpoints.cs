using JobTrail.Application.Import;
using Microsoft.AspNetCore.Http.HttpResults;

namespace JobTrail.Api.Import;

/// <summary>Import of the spreadsheet tracker: preview first, then the same request imports.</summary>
public static class ImportEndpoints
{
    public static IEndpointRouteBuilder MapImportEndpoints(this IEndpointRouteBuilder app)
    {
        var import = app.MapGroup("/api/import").WithTags("Import")
            .ProducesProblem(StatusCodes.Status400BadRequest);
        import.MapPost("/preview", PreviewAsync).WithName("PreviewImport");
        import.MapPost("/", ImportAsync).WithName("Import").ProducesProblem(StatusCodes.Status409Conflict);
        return app;
    }

    internal static async Task<Ok<ImportPreview>> PreviewAsync(
        ImportRequest request, ITrackerImportService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.PreviewAsync(request, cancellationToken));

    internal static async Task<Ok<ImportSummary>> ImportAsync(
        ImportRequest request, ITrackerImportService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.ImportAsync(request, cancellationToken));
}
