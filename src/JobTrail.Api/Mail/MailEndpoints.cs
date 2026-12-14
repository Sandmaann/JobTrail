using JobTrail.Application.Mail;
using Microsoft.AspNetCore.Http.HttpResults;

namespace JobTrail.Api.Mail;

/// <summary>Settings and status of the alert mail source; the worker reads the mailbox.</summary>
public static class MailEndpoints
{
    public static IEndpointRouteBuilder MapMailEndpoints(this IEndpointRouteBuilder app)
    {
        var mail = app.MapGroup("/api/mail").WithTags("Mail");
        mail.MapGet("/senders", GetSendersAsync).WithName("GetMailSenders");
        mail.MapPut("/senders", UpdateSendersAsync).WithName("UpdateMailSenders");
        mail.MapGet("/runs/latest", LatestRunAsync).WithName("GetLatestMailRun");
        return app;
    }

    internal static async Task<Ok<MailSendersDto>> GetSendersAsync(IMailSettingsService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.GetSendersAsync(cancellationToken));

    internal static async Task<Ok<MailSendersDto>> UpdateSendersAsync(
        MailSendersDto input, IMailSettingsService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.UpdateSendersAsync(input, cancellationToken));

    internal static async Task<Results<Ok<MailRunSummary>, NoContent>> LatestRunAsync(
        IMailSettingsService service, CancellationToken cancellationToken) =>
        await service.LatestRunAsync(cancellationToken) is { } run ? TypedResults.Ok(run) : TypedResults.NoContent();
}
