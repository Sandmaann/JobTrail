using JobTrail.Application.CoverLetters;
using JobTrail.Application.Documents;
using JobTrail.Domain.CoverLetters;
using Microsoft.AspNetCore.Http.HttpResults;

namespace JobTrail.Api.CoverLetters;

/// <summary>Layout of the cover letter PDF, and the PDFs made with it.</summary>
public static class CoverLetterLayoutEndpoints
{
    private const string Pdf = "application/pdf";

    public static IEndpointRouteBuilder MapCoverLetterLayoutEndpoints(this IEndpointRouteBuilder app)
    {
        var layout = app.MapGroup("/api/cover-letter-layout").WithTags("CoverLetterLayout")
            .ProducesProblem(StatusCodes.Status400BadRequest);
        layout.MapGet("/", GetAsync).WithName("GetCoverLetterLayout");
        layout.MapPut("/", UpdateAsync).WithName("UpdateCoverLetterLayout");

        // The session cookie is SameSite=Strict, so cross-site form posts carry no session; no antiforgery token needed.
        layout.MapPut("/files/{slot}", SetFileAsync).WithName("SetCoverLetterLayoutFile")
            .DisableAntiforgery()
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        layout.MapDelete("/files/{slot}", RemoveFileAsync).WithName("RemoveCoverLetterLayoutFile")
            .ProducesProblem(StatusCodes.Status404NotFound);
        layout.MapPost("/sample", SampleAsync).WithName("RenderCoverLetterSample")
            .Produces(StatusCodes.Status200OK, contentType: Pdf)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        app.MapPost("/api/applications/{id:guid}/cover-letter/pdf", RenderAsync).WithTags("CoverLetters").WithName("RenderCoverLetterPdf")
            .Produces(StatusCodes.Status200OK, contentType: Pdf)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        return app;
    }

    internal static async Task<Ok<CoverLetterLayoutDto>> GetAsync(
        ICoverLetterLayoutService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.GetAsync(cancellationToken));

    internal static async Task<Ok<CoverLetterLayoutDto>> UpdateAsync(
        CoverLetterLayoutSettings input, ICoverLetterLayoutService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.UpdateAsync(input, cancellationToken));

    internal static async Task<Ok<CoverLetterLayoutDto>> SetFileAsync(
        CoverLetterFileSlot slot, IFormFile file, ICoverLetterLayoutService service, CancellationToken cancellationToken)
    {
        await using var content = file.OpenReadStream();
        return TypedResults.Ok(await service.SetFileAsync(slot, new DocumentUpload(file.FileName, file.Length, content), cancellationToken));
    }

    internal static async Task<Ok<CoverLetterLayoutDto>> RemoveFileAsync(
        CoverLetterFileSlot slot, ICoverLetterLayoutService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.RemoveFileAsync(slot, cancellationToken));

    /// <summary>A PDF with a sample letter, to check the layout.</summary>
    internal static async Task<FileContentHttpResult> SampleAsync(ICoverLetterPdfService service, CancellationToken cancellationToken) =>
        TypedResults.File(await service.RenderSampleAsync(cancellationToken), Pdf);

    /// <summary>The cover letter of an application as PDF; it is not stored.</summary>
    internal static async Task<FileContentHttpResult> RenderAsync(
        Guid id, CoverLetterPdfInput input, ICoverLetterPdfService service, CancellationToken cancellationToken) =>
        TypedResults.File(await service.RenderAsync(id, input, cancellationToken), Pdf);
}
