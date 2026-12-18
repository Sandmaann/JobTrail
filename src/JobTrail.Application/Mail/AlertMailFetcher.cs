using System.Security.Cryptography;
using System.Text;
using JobTrail.Application.Ai;
using JobTrail.Application.Budgets;
using JobTrail.Application.Persistence;
using JobTrail.Domain.Budgets;
using JobTrail.Domain.Mail;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace JobTrail.Application.Mail;

/// <summary>The alert mail job: reads the dedicated mailbox and hands alert mails from allowed senders to the processor.</summary>
public interface IAlertMailFetcher
{
    /// <summary>Does nothing when no mailbox is configured. Returns the run, or null when nothing ran.</summary>
    Task<MailRunSummary?> FetchAsync(CancellationToken cancellationToken);
}

internal sealed partial class AlertMailFetcher(
    IJobTrailDbContext db,
    IMailbox mailbox,
    IAlertMailProcessor processor,
    IAiBudgets budgets,
    IAiClient ai,
    TimeProvider time,
    ILogger<AlertMailFetcher> logger) : IAlertMailFetcher
{
    /// <summary>Run logs and processed-mail records are kept this long.</summary>
    private const int KeepDays = 90;

    public async Task<MailRunSummary?> FetchAsync(CancellationToken cancellationToken)
    {
        if (!mailbox.IsConfigured)
        {
            return null;
        }

        var run = new MailRun(time.GetUtcNow(), mailbox.Address);
        db.MailRuns.Add(run);
        var counts = new Counter();
        string? error = null;
        try
        {
            await ProcessMailboxAsync(counts, cancellationToken);
        }
        catch (Exception e) when (e is MailboxException or AiException)
        {
            error = e.Message;
            LogFailed(e.GetType().Name, e.Message);
        }

        run.Finish(counts.ToCounts(), time.GetUtcNow(), error);
        await db.SaveChangesAsync(cancellationToken);
        await PruneAsync(cancellationToken);
        return new MailRunSummary(run.StartedAt, run.FinishedAt, run.Read, run.Extracted, run.Unrecognized, run.Postings, run.New, run.Waiting, run.Error);
    }

    private async Task ProcessMailboxAsync(Counter counts, CancellationToken cancellationToken)
    {
        var allowed = (await db.MailSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken))?.AllowedSenders ?? MailSettings.DefaultSenders;
        var budget = await budgets.TodayAsync(AiBudgetKind.MailExtraction, cancellationToken);
        var limit = budgets.DailyLimit(AiBudgetKind.MailExtraction);
        var aiAvailable = ai.GetStatus().Available;

        await using var session = await mailbox.OpenAsync(cancellationToken);
        var mails = await session.ListAsync(cancellationToken);
        counts.Read = mails.Count;
        try
        {
            foreach (var mail in mails)
            {
                var key = Key(mail);
                if (await db.ProcessedMails.FindAsync([key], cancellationToken) is { } done)
                {
                    // handled before, but moving it failed: move it again, no AI
                    await session.MoveAsync(mail, done.Outcome == MailOutcome.Processed ? MailTarget.Processed : MailTarget.Unrecognized, cancellationToken);
                    counts.Done++;
                    continue;
                }

                var content = await session.ReadAsync(mail, cancellationToken);
                if (!SenderAllowlist.IsAllowed(mail.From, content.Text, allowed))
                {
                    await FinishMailAsync(session, mail, key, MailOutcome.Unrecognized, cancellationToken);
                    counts.Unrecognized++;
                    counts.Done++;
                    continue;
                }

                if (!aiAvailable || budget.Remaining(limit) == 0)
                {
                    continue;
                }

                budget.CountCall();
                var result = await processor.ProcessAsync(content, cancellationToken);

                counts.Extracted++;
                counts.Postings += result.Postings;
                counts.New += result.New;
                if (!result.IsAlert)
                {
                    counts.Unrecognized++;
                }

                await FinishMailAsync(session, mail, key, result.IsAlert ? MailOutcome.Processed : MailOutcome.Unrecognized, cancellationToken);
                counts.Done++;
            }
        }
        finally
        {
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    /// <summary>Records the mail first, then moves it: if moving fails, the next run moves it without the AI.</summary>
    private async Task FinishMailAsync(IMailboxSession session, MailSummary mail, string key, MailOutcome outcome, CancellationToken cancellationToken)
    {
        db.ProcessedMails.Add(new ProcessedMail(key, outcome, time.GetUtcNow()));
        await db.SaveChangesAsync(cancellationToken);
        await session.MoveAsync(mail, outcome == MailOutcome.Processed ? MailTarget.Processed : MailTarget.Unrecognized, cancellationToken);
    }

    /// <summary>The Message-ID, or a hash of sender, subject and date when the mail has none.</summary>
    internal static string Key(MailSummary mail)
    {
        if (!string.IsNullOrWhiteSpace(mail.MessageId) && mail.MessageId.Trim().Length <= ProcessedMail.KeyMaxLength)
        {
            return mail.MessageId.Trim();
        }

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{mail.From}\n{mail.Subject}\n{mail.Date:O}"));
        return "sha256:" + Convert.ToHexStringLower(hash);
    }

    private async Task PruneAsync(CancellationToken cancellationToken)
    {
        var oldest = time.GetUtcNow().AddDays(-KeepDays);
        await db.MailRuns.Where(r => r.StartedAt < oldest).ExecuteDeleteAsync(cancellationToken);
        await db.ProcessedMails.Where(m => m.ProcessedAt < oldest).ExecuteDeleteAsync(cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Alert mail run failed ({ErrorType}): {Error}")]
    private partial void LogFailed(string errorType, string error);

    private sealed class Counter
    {
        public int Read { get; set; }

        /// <summary>Mails moved out of the source folder in this run.</summary>
        public int Done { get; set; }

        public int Extracted { get; set; }

        public int Unrecognized { get; set; }

        public int Postings { get; set; }

        public int New { get; set; }

        public MailRunCounts ToCounts() => new(Read, Extracted, Unrecognized, Postings, New, Read - Done);
    }
}
