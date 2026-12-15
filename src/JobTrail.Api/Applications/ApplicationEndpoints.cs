using JobTrail.Application.Applications;
using JobTrail.Application.Postings;
using JobTrail.Application.Research;
using JobTrail.Application.Salary;
using JobTrail.Domain.Applications;
using Microsoft.AspNetCore.Http.HttpResults;

namespace JobTrail.Api.Applications;

/// <summary>Applications, their history and postings. Errors are mapped by <see cref="Errors.ServiceExceptionHandler"/>.</summary>
public static class ApplicationEndpoints
{
    /// <summary>"Due" means overdue or due within this many days.</summary>
    public const int DueWithinDays = 7;

    public static IEndpointRouteBuilder MapApplicationEndpoints(this IEndpointRouteBuilder app)
    {
        var applications = app.MapGroup("/api/applications").WithTags("Applications")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);
        applications.MapGet("/", ListApplicationsAsync).WithName("ListApplications");
        applications.MapGet("/due", ListDueApplicationsAsync).WithName("ListDueApplications");
        applications.MapGet("/{id:guid}", GetApplicationAsync).WithName("GetApplication");
        applications.MapPost("/", CreateApplicationAsync).WithName("CreateApplication");
        applications.MapPut("/{id:guid}", UpdateApplicationAsync).WithName("UpdateApplication");
        applications.MapPost("/{id:guid}/status", ChangeStatusAsync).WithName("ChangeApplicationStatus");
        applications.MapPost("/{id:guid}/archive", ArchiveApplicationAsync).WithName("ArchiveApplication");
        applications.MapPost("/{id:guid}/restore", RestoreApplicationAsync).WithName("RestoreApplication");
        applications.MapDelete("/{id:guid}", DeleteApplicationAsync).WithName("DeleteApplication");
        applications.MapPost("/{id:guid}/history", AddHistoryEntryAsync).WithName("AddHistoryEntry");
        applications.MapPut("/{id:guid}/history/{entryId:guid}", UpdateHistoryEntryAsync).WithName("UpdateHistoryEntry");
        applications.MapDelete("/{id:guid}/history/{entryId:guid}", DeleteHistoryEntryAsync).WithName("DeleteHistoryEntry");

        var postings = app.MapGroup("/api/postings").WithTags("Postings")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);
        postings.MapGet("/", ListPostingsAsync).WithName("ListPostings");
        postings.MapGet("/saved", ListSavedPostingsAsync).WithName("ListSavedPostings");
        postings.MapGet("/inbox", ListInboxAsync).WithName("ListInboxPostings");
        postings.MapGet("/inbox/count", CountInboxAsync).WithName("CountInboxPostings");
        postings.MapGet("/{id:guid}", GetPostingAsync).WithName("GetPosting");
        postings.MapPost("/{id:guid}/archive", ArchivePostingAsync).WithName("ArchivePosting");
        postings.MapPost("/{id:guid}/research", ResearchPostingAsync).WithName("ResearchPosting")
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status502BadGateway)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .ProducesProblem(StatusCodes.Status504GatewayTimeout);
        postings.MapPost("/{id:guid}/salary-estimate", EstimateSalaryAsync).WithName("EstimatePostingSalary")
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status502BadGateway)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .ProducesProblem(StatusCodes.Status504GatewayTimeout);
        postings.MapPost("/{id:guid}/restore", RestorePostingAsync).WithName("RestorePosting");
        postings.MapPut("/{id:guid}", UpdatePostingAsync).WithName("UpdatePosting");
        postings.MapPost("/{id:guid}/sightings", AddSightingAsync).WithName("AddSighting");
        postings.MapPost("/{id:guid}/status", ChangePostingStatusAsync).WithName("ChangePostingStatus");
        postings.MapPost("/{id:guid}/move", MovePostingAsync).WithName("MovePosting");

        return app;
    }

    internal static async Task<Ok<IReadOnlyList<ApplicationSummary>>> ListApplicationsAsync(
        IJobApplicationService service,
        CancellationToken cancellationToken,
        ApplicationStatus? status = null,
        bool includeArchived = false,
        Guid? companyId = null) =>
        TypedResults.Ok(await service.ListAsync(new ApplicationQuery(status, includeArchived, companyId), cancellationToken));

    internal static async Task<Ok<IReadOnlyList<DueApplication>>> ListDueApplicationsAsync(IJobApplicationService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.DueAsync(DueWithinDays, cancellationToken));

    internal static async Task<Ok<ApplicationResponse>> GetApplicationAsync(Guid id, IJobApplicationService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.GetAsync(id, cancellationToken));

    internal static async Task<Created<ApplicationResponse>> CreateApplicationAsync(
        CreateApplicationInput input, IJobApplicationService service, CancellationToken cancellationToken)
    {
        var application = await service.CreateAsync(input, cancellationToken);
        return TypedResults.Created($"/api/applications/{application.Id}", application);
    }

    internal static async Task<Ok<ApplicationResponse>> UpdateApplicationAsync(
        Guid id, ApplicationInput input, IJobApplicationService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.UpdateAsync(id, input, cancellationToken));

    internal static async Task<Ok<ApplicationResponse>> ChangeStatusAsync(
        Guid id, ChangeStatusInput input, IJobApplicationService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.ChangeStatusAsync(id, input.Status, cancellationToken));

    internal static async Task<Ok<MovePostingResult>> MovePostingAsync(
        Guid id, MovePostingInput input, IJobPostingService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.MoveAsync(id, input, cancellationToken));

    internal static async Task<Ok<JobPostingResponse>> ChangePostingStatusAsync(
        Guid id, ChangePostingStatusInput input, IJobPostingService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.ChangeStatusAsync(id, input.Status, cancellationToken));

    internal static async Task<Ok<IReadOnlyList<SavedPostingSummary>>> ListSavedPostingsAsync(
        IJobPostingService service, CancellationToken cancellationToken, bool includeArchived = false) =>
        TypedResults.Ok(await service.ListSavedAsync(includeArchived, cancellationToken));

    internal static async Task<Ok<IReadOnlyList<InboxPosting>>> ListInboxAsync(
        IJobPostingService service, CancellationToken cancellationToken, bool dismissed = false, string? source = null) =>
        TypedResults.Ok(await service.ListInboxAsync(dismissed, source, cancellationToken));

    internal static async Task<Ok<InboxCount>> CountInboxAsync(IJobPostingService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.CountInboxAsync(cancellationToken));

    internal static async Task<NoContent> ArchivePostingAsync(Guid id, IJobPostingService service, CancellationToken cancellationToken)
    {
        await service.ArchiveAsync(id, cancellationToken);
        return TypedResults.NoContent();
    }

    internal static async Task<NoContent> RestorePostingAsync(Guid id, IJobPostingService service, CancellationToken cancellationToken)
    {
        await service.RestoreAsync(id, cancellationToken);
        return TypedResults.NoContent();
    }

    internal static async Task<NoContent> ArchiveApplicationAsync(Guid id, IJobApplicationService service, CancellationToken cancellationToken)
    {
        await service.ArchiveAsync(id, cancellationToken);
        return TypedResults.NoContent();
    }

    internal static async Task<NoContent> RestoreApplicationAsync(Guid id, IJobApplicationService service, CancellationToken cancellationToken)
    {
        await service.RestoreAsync(id, cancellationToken);
        return TypedResults.NoContent();
    }

    internal static async Task<NoContent> DeleteApplicationAsync(Guid id, IJobApplicationService service, CancellationToken cancellationToken)
    {
        await service.DeleteAsync(id, cancellationToken);
        return TypedResults.NoContent();
    }

    internal static async Task<Ok<ApplicationResponse>> AddHistoryEntryAsync(
        Guid id, HistoryEntryInput input, IJobApplicationService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.AddHistoryEntryAsync(id, input, cancellationToken));

    internal static async Task<Ok<ApplicationResponse>> UpdateHistoryEntryAsync(
        Guid id, Guid entryId, HistoryEntryInput input, IJobApplicationService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.UpdateHistoryEntryAsync(id, entryId, input, cancellationToken));

    internal static async Task<Ok<ApplicationResponse>> DeleteHistoryEntryAsync(
        Guid id, Guid entryId, IJobApplicationService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.DeleteHistoryEntryAsync(id, entryId, cancellationToken));

    internal static async Task<Ok<IReadOnlyList<JobPostingSummary>>> ListPostingsAsync(
        Guid companyId, IJobPostingService service, CancellationToken cancellationToken, bool includeArchived = false) =>
        TypedResults.Ok(await service.ListAsync(companyId, includeArchived, cancellationToken));

    internal static async Task<Ok<JobPostingResponse>> GetPostingAsync(Guid id, IJobPostingService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.GetAsync(id, cancellationToken));

    /// <summary>Researches the posting on the web right away; counts against today's research limit (409 when used up).</summary>
    internal static async Task<Ok<JobPostingResponse>> ResearchPostingAsync(
        Guid id, IPostingResearchService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.ResearchNowAsync(id, cancellationToken));

    /// <summary>Estimates the posting's salary with the AI and web search and stores it on the posting.</summary>
    internal static async Task<Ok<JobPostingResponse>> EstimateSalaryAsync(
        Guid id, ISalaryEstimateService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.EstimateAsync(id, cancellationToken));

    internal static async Task<Ok<JobPostingResponse>> UpdatePostingAsync(
        Guid id, JobPostingInput input, IJobPostingService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.UpdateAsync(id, input, cancellationToken));

    internal static async Task<Ok<JobPostingResponse>> AddSightingAsync(
        Guid id, SightingInput input, IJobPostingService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.AddSightingAsync(id, input, cancellationToken));
}
