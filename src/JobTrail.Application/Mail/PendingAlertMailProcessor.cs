namespace JobTrail.Application.Mail;

/// <summary>Placeholder until the AI extraction of alert mails exists (#124); the job is off until then.</summary>
internal sealed class PendingAlertMailProcessor : IAlertMailProcessor
{
    public Task<AlertMailResult> ProcessAsync(MailContent mail, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("Alert mail extraction is not available yet.");
}
