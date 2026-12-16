using JobTrail.Application.Documents;
using JobTrail.Domain.Documents;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace JobTrail.Api.Documents;

/// <summary>Master documents (CV, references …) with their versions. Uploads are multipart forms.</summary>
public static class MasterDocumentEndpoints
{
    public static IEndpointRouteBuilder MapMasterDocumentEndpoints(this IEndpointRouteBuilder app)
    {
        var documents = app.MapGroup("/api/master-documents").WithTags("MasterDocuments")
            .ProducesProblem(StatusCodes.Status400BadRequest);
        documents.MapGet("/", ListAsync).WithName("ListMasterDocuments");

        // The session cookie is SameSite=Strict, so cross-site form posts carry no session; no antiforgery token needed.
        documents.MapPost("/", CreateAsync).WithName("CreateMasterDocument")
            .DisableAntiforgery()
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        documents.MapPost("/{id:guid}/versions", AddVersionAsync).WithName("AddMasterDocumentVersion")
            .DisableAntiforgery()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        documents.MapPut("/{id:guid}", UpdateAsync).WithName("UpdateMasterDocument")
            .ProducesProblem(StatusCodes.Status404NotFound);
        documents.MapDelete("/{id:guid}", DeleteAsync).WithName("DeleteMasterDocument")
            .ProducesProblem(StatusCodes.Status404NotFound);
        documents.MapGet("/{id:guid}/versions/{versionId:guid}/file", DownloadAsync).WithName("DownloadMasterDocumentVersion")
            .Produces(StatusCodes.Status200OK, contentType: "application/octet-stream")
            .ProducesProblem(StatusCodes.Status404NotFound);
        return app;
    }

    internal static async Task<Ok<IReadOnlyList<MasterDocumentDto>>> ListAsync(
        IMasterDocumentService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.ListAsync(cancellationToken));

    internal static async Task<Created<MasterDocumentDto>> CreateAsync(
        IFormFile file,
        [FromForm] string name,
        [FromForm] MasterDocumentKind kind,
        [FromForm] bool selectedByDefault,
        IMasterDocumentService service,
        CancellationToken cancellationToken)
    {
        await using var content = file.OpenReadStream();
        var created = await service.CreateAsync(
            new MasterDocumentInput(name, kind, selectedByDefault), new DocumentUpload(file.FileName, file.Length, content), cancellationToken);
        return TypedResults.Created($"/api/master-documents/{created.Id}", created);
    }

    internal static async Task<Ok<MasterDocumentDto>> AddVersionAsync(
        Guid id, IFormFile file, IMasterDocumentService service, CancellationToken cancellationToken)
    {
        await using var content = file.OpenReadStream();
        return TypedResults.Ok(await service.AddVersionAsync(id, new DocumentUpload(file.FileName, file.Length, content), cancellationToken));
    }

    internal static async Task<Ok<MasterDocumentDto>> UpdateAsync(
        Guid id, MasterDocumentInput input, IMasterDocumentService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.UpdateAsync(id, input, cancellationToken));

    internal static async Task<NoContent> DeleteAsync(Guid id, IMasterDocumentService service, CancellationToken cancellationToken)
    {
        await service.DeleteAsync(id, cancellationToken);
        return TypedResults.NoContent();
    }

    /// <summary>The file of a version; shown in the browser (PDF preview) unless <paramref name="download"/> is set.</summary>
    internal static async Task<FileStreamHttpResult> DownloadAsync(
        Guid id, Guid versionId, bool? download, HttpContext context, IMasterDocumentService service, CancellationToken cancellationToken)
    {
        var file = await service.OpenVersionAsync(id, versionId, cancellationToken);
        if (download == true)
        {
            return TypedResults.File(file.Content, file.ContentType, file.FileName);
        }

        context.Response.Headers.ContentDisposition =
            new ContentDispositionHeaderValue("inline") { FileNameStar = file.FileName }.ToString();
        return TypedResults.Stream(file.Content, file.ContentType);
    }
}
