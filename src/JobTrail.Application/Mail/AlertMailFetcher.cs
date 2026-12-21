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

    /// <summary>
    /// When the user asked for it: moves the mails of the "not recognized" folder back, forgets that they were handled and
    /// runs as <see cref="FetchAsync"/>. Returns null when nothing was requested or no mailbox is configured.
    /// </summary>
    Task<MailRunSummary?> ReprocessIfRequestedAsync(CancellationToken cancellationToken);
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

    /// <summary>The regular run and a reprocess run are separate jobs; they must never read the mailbox at the same time.</summary>
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public Task<MailRunSummary?> FetchAsync(CancellationToken cancellationToken) => RunAsync(reprocess: false, cancellationToken);

    public async Task<MailRunSummary?> ReprocessIfRequestedAsync(CancellationToken cancellationToken)
    {
        var requested = await db.MailSettings.AsNoTracking().AnyAsync(s => s.ReprocessRequestedAt != null, cancellationToken);
        return requested ? await RunAsync(reprocess: true, cancellationToken) : null;
    }

    private async Task<MailRunSummary?> RunAsync(bool reprocess, CancellationToken cancellationToken)
    {
        await Gate.WaitAsync(cancellationToken);
        try
        {
            return await RunLockedAsync(reprocess, cancellationToken);
        }
        finally
        {
            Gate.Release();
        }
    }

    private async Task<MailRunSummary?> RunLockedAsync(bool reprocess, CancellationToken cancellationToken)
    {
        if (!mailbox.IsConfigured)
        {
            return null;
        }

        if (reprocess)
        {
            // cleared before the run, so a failing mailbox does not log a failed run every minute
            if (await db.MailSettings.FirstOrDefaultAsync(cancellationToken) is not { ReprocessRequestedAt: not null } settings)
            {
                return null;
            }

            settings.ClearReprocessRequest();
            await db.SaveChangesAsync(cancellationToken);
        }

        var run = new MailRun(time.GetUtcNow(), mailbox.Address);
        db.MailRuns.Add(run);
        var counts = new Counter();
        string? error = null;
        try
        {
            await ProcessMailboxAsync(reprocess, counts, cancellationToken);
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

    private async Task ProcessMailboxAsync(bool reprocess, Counter counts, CancellationToken cancellationToken)
    {
        var settings = await db.MailSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        var allowed = settings?.AllowedSenders ?? MailSettings.DefaultSenders;
        var aliasDomains = settings?.AliasDomains ?? MailSettings.DefaultAliasDomains;
        var budget = await budgets.TodayAsync(AiBudgetKind.MailExtraction, cancellationToken);
        var limit = budgets.DailyLimit(AiBudgetKind.MailExtraction);
        var aiAvailable = ai.GetStatus().Available;

        await using var session = await mailbox.OpenAsync(cancellationToken);
        if (reprocess)
        {
            await RestoreUnrecognizedAsync(session, cancellationToken);
        }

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
                if (!SenderAllowlist.IsAllowed(mail.From, content.Text, allowed, aliasDomains))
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

    /// <summary>
    /// Moves the "not recognized" mails back to the source folder and forgets them as handled (only those recorded as not
    /// recognized), so the run reads them again: the sender check with the current settings, then the AI.
    /// </summary>
    private async Task RestoreUnrecognizedAsync(IMailboxSession session, CancellationToken cancellationToken)
    {
        var restored = await session.RestoreUnrecognizedAsync(cancellationToken);
        var keys = restored.Select(Key).ToList();
        await db.ProcessedMails
            .Where(m => keys.Contains(m.Key) && m.Outcome == MailOutcome.Unrecognized)
            .ExecuteDeleteAsync(cancellationToken);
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
