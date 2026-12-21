namespace JobTrail.Application.Mail;

/// <summary>
/// Senders whose mails go to the AI (addresses or domains), and the domains of alias services whose reverse aliases
/// ("jobs_at_example_com_abcde@passmail.net") are checked by the original sender they name.
/// </summary>
public sealed record MailSendersDto(IReadOnlyList<string> AllowedSenders, IReadOnlyList<string> AliasDomains);

/// <summary>The latest alert mail run; see <see cref="Domain.Mail.MailRun"/> for the counts.</summary>
public sealed record MailRunSummary(
    DateTimeOffset StartedAt,
    DateTimeOffset? FinishedAt,
    int Read,
    int Extracted,
    int Unrecognized,
    int Postings,
    int New,
    int Waiting,
    string? Error);

/// <summary>
/// State of the alert mail source for the settings page. <c>LatestRun</c> is null until the worker has read the mailbox
/// once (it does not run without IMAP settings); <c>UnrecognizedTotal</c> counts the mails moved to the "not recognized"
/// folder in the runs kept (90 days). <c>MailboxAddress</c> is the address of the mailbox as of the latest run, for copying.
/// <c>ReprocessRequestedAt</c> is set while a request to read the "not recognized" mails again waits for the worker.
/// </summary>
public sealed record MailStatus(MailRunSummary? LatestRun, int UnrecognizedTotal, string? MailboxAddress, DateTimeOffset? ReprocessRequestedAt);

/// <summary>What the processing of one alert mail found.</summary>
/// <param name="IsAlert">False when the mail holds no job postings; it then goes to the "not recognized" folder.</param>
/// <param name="Postings">Postings found in the mail.</param>
/// <param name="New">Of those, new postings in the inbox.</param>
public sealed record AlertMailResult(bool IsAlert, int Postings, int New);

/// <summary>Turns one alert mail into postings in the inbox (AI extraction, then the job source intake).</summary>
public interface IAlertMailProcessor
{
    /// <exception cref="Ai.AiException">The AI call failed; the mail stays for the next run.</exception>
    Task<AlertMailResult> ProcessAsync(MailContent mail, CancellationToken cancellationToken);
}
