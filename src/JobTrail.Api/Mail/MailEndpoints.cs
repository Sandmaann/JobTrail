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
        mail.MapGet("/status", StatusAsync).WithName("GetMailStatus");
        mail.MapPost("/reprocess", ReprocessAsync).WithName("ReprocessUnrecognizedMails");
        return app;
    }

    internal static async Task<Ok<MailSendersDto>> GetSendersAsync(IMailSettingsService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.GetSendersAsync(cancellationToken));

    internal static async Task<Ok<MailSendersDto>> UpdateSendersAsync(
        MailSendersDto input, IMailSettingsService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.UpdateSendersAsync(input, cancellationToken));

    internal static async Task<Ok<MailStatus>> StatusAsync(IMailSettingsService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.StatusAsync(cancellationToken));

    /// <summary>The worker picks the request up within a minute and reads the "not recognized" mails again.</summary>
    internal static async Task<Ok<MailStatus>> ReprocessAsync(IMailSettingsService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.RequestReprocessAsync(cancellationToken));
}
