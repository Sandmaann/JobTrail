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
        exception is DomainException or NotFoundException or ConflictException or BadHttpRequestException;

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        (int Status, string Code, string Detail)? problem = exception switch
        {
            DomainException e => (StatusCodes.Status400BadRequest, e.Code, e.Message),
            NotFoundException e => (StatusCodes.Status404NotFound, NotFoundCode, e.Message),
            ConflictException e => (StatusCodes.Status409Conflict, e.Code, e.Message),
            BadHttpRequestException e => (e.StatusCode, ValidationCode, "The request body is invalid."),
            _ => null,
        };
        if (problem is not { } p)
        {
            return false;
        }

        httpContext.Response.StatusCode = p.Status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails =
            {
                Status = p.Status,
                Detail = p.Detail,
                Extensions = { ["code"] = p.Code },
            },
        });
    }
}
