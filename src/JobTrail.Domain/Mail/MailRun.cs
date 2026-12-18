using JobTrail.Domain.Common;

namespace JobTrail.Domain.Mail;

/// <summary>One run of the alert mail job: what it read, what it did with it, or why it failed.</summary>
public sealed class MailRun
{
    public const int ErrorMaxLength = 500;

    public const int AddressMaxLength = 320;

    public MailRun(DateTimeOffset startedAt, string? mailboxAddress = null)
    {
        Id = Guid.NewGuid();
        StartedAt = startedAt;
        MailboxAddress = Guard.Optional(mailboxAddress) is { Length: <= AddressMaxLength } address ? address : null;
    }

    private MailRun()
    {
    }

    public Guid Id { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    /// <summary>Address of the mailbox that was read, shown in the settings; null when the user name is not an address.</summary>
    public string? MailboxAddress { get; private set; }

    public DateTimeOffset? FinishedAt { get; private set; }

    /// <summary>Mails found in the mailbox.</summary>
    public int Read { get; private set; }

    /// <summary>Alert mails the AI read.</summary>
    public int Extracted { get; private set; }

    /// <summary>Mails moved to the "not recognized" folder: unknown sender or no postings in them.</summary>
    public int Unrecognized { get; private set; }

    /// <summary>Postings found in the extracted mails.</summary>
    public int Postings { get; private set; }

    /// <summary>Of those, new postings in the inbox.</summary>
    public int New { get; private set; }

    /// <summary>Mails left in the mailbox for a later run (daily limit reached or AI off).</summary>
    public int Waiting { get; private set; }

    public string? Error { get; private set; }

    public void Finish(MailRunCounts counts, DateTimeOffset finishedAt, string? error = null)
    {
        Read = Guard.NotNegative(counts.Read, nameof(Read)) ?? 0;
        Extracted = Guard.NotNegative(counts.Extracted, nameof(Extracted)) ?? 0;
        Unrecognized = Guard.NotNegative(counts.Unrecognized, nameof(Unrecognized)) ?? 0;
        Postings = Guard.NotNegative(counts.Postings, nameof(Postings)) ?? 0;
        New = Guard.NotNegative(counts.New, nameof(New)) ?? 0;
        Waiting = Guard.NotNegative(counts.Waiting, nameof(Waiting)) ?? 0;
        FinishedAt = finishedAt;
        Error = Guard.Optional(error) is { } message && message.Length > ErrorMaxLength ? message[..ErrorMaxLength] : Guard.Optional(error);
    }
}

/// <summary>The counts of a mail run.</summary>
public sealed record MailRunCounts(int Read = 0, int Extracted = 0, int Unrecognized = 0, int Postings = 0, int New = 0, int Waiting = 0);
