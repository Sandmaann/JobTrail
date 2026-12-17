using JobTrail.Application.Documents;
using Microsoft.AspNetCore.Http.HttpResults;

namespace JobTrail.Api.Documents;

/// <summary>Settings of the documents folder.</summary>
public static class DocumentSettingsEndpoints
{
    public static IEndpointRouteBuilder MapDocumentSettingsEndpoints(this IEndpointRouteBuilder app)
    {
        var settings = app.MapGroup("/api/document-settings").WithTags("DocumentSettings");
        settings.MapGet("/", GetAsync).WithName("GetDocumentSettings");
        settings.MapPut("/", UpdateAsync).WithName("UpdateDocumentSettings")
            .ProducesProblem(StatusCodes.Status400BadRequest);
        return app;
    }

    internal static async Task<Ok<DocumentSettingsDto>> GetAsync(
        IDocumentSettingsService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.GetAsync(cancellationToken));

    internal static async Task<Ok<DocumentSettingsDto>> UpdateAsync(
        DocumentSettingsDto input, IDocumentSettingsService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.UpdateAsync(input, cancellationToken));
}
