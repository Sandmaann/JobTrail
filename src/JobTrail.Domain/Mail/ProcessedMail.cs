using JobTrail.Domain.Common;

namespace JobTrail.Domain.Mail;

/// <summary>Where a looked-at mail went.</summary>
public enum MailOutcome
{
    Processed = 0,
    Unrecognized = 1,
}

/// <summary>A mail that was handled once, so it is never sent to the AI twice (e.g. when moving it failed).</summary>
public sealed class ProcessedMail
{
    public const int KeyMaxLength = 500;

    public ProcessedMail(string key, MailOutcome outcome, DateTimeOffset processedAt)
    {
        Key = Guard.Required(key, nameof(Key));
        if (Key.Length > KeyMaxLength)
        {
            throw new DomainException(DomainErrorCodes.OutOfRange, $"Key must be at most {KeyMaxLength} characters.");
        }

        Outcome = outcome;
        ProcessedAt = processedAt;
    }

    private ProcessedMail()
    {
    }

    /// <summary>The Message-ID, or a hash of sender, subject and date for mails without one.</summary>
    public string Key { get; private set; } = string.Empty;

    public MailOutcome Outcome { get; private set; }

    public DateTimeOffset ProcessedAt { get; private set; }
}
