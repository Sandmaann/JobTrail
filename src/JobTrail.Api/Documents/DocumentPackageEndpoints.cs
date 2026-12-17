using System.IO.Compression;
using JobTrail.Application.Documents;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Net.Http.Headers;

namespace JobTrail.Api.Documents;

/// <summary>Document packages of an application: create, look into, download, mark as sent.</summary>
public static class DocumentPackageEndpoints
{
    public static IEndpointRouteBuilder MapDocumentPackageEndpoints(this IEndpointRouteBuilder app)
    {
        var ofApplication = app.MapGroup("/api/applications/{applicationId:guid}/packages").WithTags("DocumentPackages")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);
        ofApplication.MapGet("/", ListAsync).WithName("ListDocumentPackages");
        ofApplication.MapPost("/", CreateAsync).WithName("CreateDocumentPackage")
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        var packages = app.MapGroup("/api/packages/{id:guid}").WithTags("DocumentPackages")
            .ProducesProblem(StatusCodes.Status404NotFound);

        // The session cookie is SameSite=Strict, so cross-site form posts carry no session; no antiforgery token needed.
        packages.MapPost("/files", AddFileAsync).WithName("AddPackageFile")
            .DisableAntiforgery()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        packages.MapPut("/sent", MarkSentAsync).WithName("MarkPackageSent")
            .ProducesProblem(StatusCodes.Status400BadRequest);
        packages.MapGet("/files/{fileId:guid}", DownloadAsync).WithName("DownloadPackageFile")
            .Produces(StatusCodes.Status200OK, contentType: "application/octet-stream");
        packages.MapGet("/zip", DownloadAllAsync).WithName("DownloadPackage")
            .Produces(StatusCodes.Status200OK, contentType: "application/zip");
        return app;
    }

    internal static async Task<Ok<IReadOnlyList<DocumentPackageDto>>> ListAsync(
        Guid applicationId, IDocumentPackageService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.ListAsync(applicationId, cancellationToken));

    internal static async Task<Created<CreatePackageResponse>> CreateAsync(
        Guid applicationId, CreatePackageInput input, IDocumentPackageService service, CancellationToken cancellationToken) =>
        TypedResults.Created($"/api/applications/{applicationId}/packages", await service.CreateAsync(applicationId, input, cancellationToken));

    internal static async Task<Ok<DocumentPackageDto>> AddFileAsync(
        Guid id, IFormFile file, IDocumentPackageService service, CancellationToken cancellationToken)
    {
        await using var content = file.OpenReadStream();
        return TypedResults.Ok(await service.AddFileAsync(id, new DocumentUpload(file.FileName, file.Length, content), cancellationToken));
    }

    internal static async Task<Ok<DocumentPackageDto>> MarkSentAsync(
        Guid id, MarkPackageSentInput input, IDocumentPackageService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.MarkSentAsync(id, input, cancellationToken));

    /// <summary>A file of the package; shown in the browser (PDF preview) unless <paramref name="download"/> is set.</summary>
    internal static async Task<FileStreamHttpResult> DownloadAsync(
        Guid id, Guid fileId, bool? download, HttpContext context, IDocumentPackageService service, CancellationToken cancellationToken)
    {
        var file = await service.OpenFileAsync(id, fileId, cancellationToken);
        if (download == true)
        {
            return TypedResults.File(file.Content, file.ContentType, file.FileName);
        }

        context.Response.Headers.ContentDisposition =
            new ContentDispositionHeaderValue("inline") { FileNameStar = file.FileName }.ToString();
        return TypedResults.Stream(file.Content, file.ContentType);
    }

    /// <summary>All files of the package as a ZIP, written directly to the response.</summary>
    internal static async Task<PushStreamHttpResult> DownloadAllAsync(
        Guid id, HttpContext context, IDocumentPackageService service, CancellationToken cancellationToken)
    {
        var archive = await service.OpenAllAsync(id, cancellationToken);

        // ZipArchive still writes the entry headers synchronously, even through its async methods
        if (context.Features.Get<IHttpBodyControlFeature>() is { } body)
        {
            body.AllowSynchronousIO = true;
        }

        return TypedResults.Stream(output => WriteZipAsync(archive, output, cancellationToken), "application/zip", archive.Name);
    }

    private static async Task WriteZipAsync(PackageArchive archive, Stream output, CancellationToken cancellationToken)
    {
        try
        {
            await using var zip = await ZipArchive.CreateAsync(
                output, ZipArchiveMode.Create, leaveOpen: true, entryNameEncoding: null, cancellationToken);
            foreach (var file in archive.Files)
            {
                await using var entry = await zip.CreateEntry(file.FileName, CompressionLevel.Fastest).OpenAsync(cancellationToken);
                await file.Content.CopyToAsync(entry, cancellationToken);
            }
        }
        finally
        {
            foreach (var file in archive.Files)
            {
                await file.Content.DisposeAsync();
            }
        }
    }
}
