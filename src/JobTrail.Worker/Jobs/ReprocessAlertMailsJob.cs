using JobTrail.Application.Mail;
using JobTrail.Application.Scheduling;

namespace JobTrail.Worker.Jobs;

/// <summary>
/// Checks every minute whether the user asked to read the "not recognized" alert mails again; only then the mailbox is
/// opened. The web app has no mailbox access, so the request goes through the database.
/// </summary>
public sealed class ReprocessAlertMailsJob(IAlertMailFetcher fetcher) : IScheduledJob
{
    public const string JobName = "ReprocessAlertMails";

    public string Name => JobName;

    public Task ExecuteAsync(CancellationToken cancellationToken) => fetcher.ReprocessIfRequestedAsync(cancellationToken);
}
