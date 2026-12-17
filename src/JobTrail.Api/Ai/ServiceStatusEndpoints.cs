using JobTrail.Application.Ai;
using Microsoft.AspNetCore.Http.HttpResults;

namespace JobTrail.Api.Ai;

/// <summary>Which services with keys are set up in the server's configuration. Never contains the values.</summary>
public sealed record ServiceStatus(bool Ai, bool Mailbox, bool Adzuna);

/// <summary>
/// Only the worker gets the access to mailbox and Adzuna. The app is told through <c>Services:Mailbox</c> and
/// <c>Services:Adzuna</c> (any value, set by the compose file) that they are there.
/// </summary>
public static class ServiceStatusEndpoints
{
    public const string SectionName = "Services";

    public static IEndpointRouteBuilder MapServiceStatusEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/services", GetStatus).WithTags("Services").WithName("GetServiceStatus");
        return app;
    }

    internal static Ok<ServiceStatus> GetStatus(IAiClient ai, IConfiguration configuration)
    {
        var services = configuration.GetSection(SectionName);
        return TypedResults.Ok(new ServiceStatus(
            ai.GetStatus().Available,
            !string.IsNullOrWhiteSpace(services[nameof(ServiceStatus.Mailbox)]),
            !string.IsNullOrWhiteSpace(services[nameof(ServiceStatus.Adzuna)])));
    }
}
