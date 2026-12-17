using JobTrail.Application.Ai;
using JobTrail.Application.Common;
using JobTrail.Domain.Common;
using Microsoft.AspNetCore.Diagnostics;

namespace JobTrail.Api.Errors;

/// <summary>
/// Turns domain and service exceptions into problem responses with a stable <c>code</c> extension,
/// so endpoints only describe the success path.
/// </summary>
internal sealed class ServiceExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public const string ValidationCode = "validation";
    public const string NotFoundCode = "not_found";

    /// <summary>Exceptions this handler turns into responses; they are expected outcomes and not logged as errors.</summary>
    public static bool IsExpected(Exception exception) =>
        exception is DomainException or NotFoundException or ConflictException or UnprocessableException or BadHttpRequestException or AiException;

    /// <summary>
    /// HTTP status for an AI error code. Failures on the provider's side are 502/504; the AI client logs them
    /// (and the AI log keeps the details), so the handler treats them as expected.
    /// </summary>
    internal static int AiStatusCode(string code) => code switch
    {
        AiErrorCodes.Unavailable => StatusCodes.Status503ServiceUnavailable,
        AiErrorCodes.RateLimited => StatusCodes.Status429TooManyRequests,
        AiErrorCodes.Timeout => StatusCodes.Status504GatewayTimeout,
        AiErrorCodes.Refused => StatusCodes.Status422UnprocessableEntity,
        _ => StatusCodes.Status502BadGateway,
    };

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        (int Status, string Code, string Detail)? problem = exception switch
        {
            DomainException e => (StatusCodes.Status400BadRequest, e.Code, e.Message),
            NotFoundException e => (StatusCodes.Status404NotFound, NotFoundCode, e.Message),
            ConflictException e => (StatusCodes.Status409Conflict, e.Code, e.Message),
            UnprocessableException e => (StatusCodes.Status422UnprocessableEntity, e.Code, e.Message),
            BadHttpRequestException e => (e.StatusCode, ValidationCode, "The request body is invalid."),
            AiException e => (AiStatusCode(e.Code), e.Code, e.Message),
            _ => null,
        };
        if (problem is not { } p)
        {
            return false;
        }

        httpContext.Response.StatusCode = p.Status;
        var context = new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails =
            {
                Status = p.Status,
                Detail = p.Detail,
                Extensions = { ["code"] = p.Code },
            },
        };
        if (exception is UnprocessableException { Details.Count: > 0 } unprocessable)
        {
            context.ProblemDetails.Extensions["values"] = unprocessable.Details;
        }

        return await problemDetails.TryWriteAsync(context);
    }
}
