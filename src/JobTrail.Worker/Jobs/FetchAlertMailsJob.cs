using JobTrail.Application.Mail;
using JobTrail.Application.Scheduling;

namespace JobTrail.Worker.Jobs;

/// <summary>Reads job alert mails from the dedicated mailbox into the inbox.</summary>
public sealed class FetchAlertMailsJob(IAlertMailFetcher fetcher) : IScheduledJob
{
    public const string JobName = "FetchAlertMails";

    public string Name => JobName;

    public Task ExecuteAsync(CancellationToken cancellationToken) => fetcher.FetchAsync(cancellationToken);
}
