namespace JobTrail.Application.Mail;

/// <summary>The dedicated mailbox for job alert mails. Never a personal mailbox.</summary>
public interface IMailbox
{
    /// <summary>False when no mailbox is configured; the mail source is then off.</summary>
    bool IsConfigured { get; }

    /// <summary>The mail address of the mailbox, if known; shown in the settings so alerts can be sent to it.</summary>
    string? Address { get; }

    /// <summary>Connects and makes sure the target folders exist.</summary>
    /// <exception cref="MailboxException">The connection or login failed.</exception>
    Task<IMailboxSession> OpenAsync(CancellationToken cancellationToken);
}

/// <summary>An open connection to the mailbox; dispose to disconnect.</summary>
public interface IMailboxSession : IAsyncDisposable
{
    /// <summary>All mails in the source folder, oldest first. Processed mails are moved out, so these are the new ones.</summary>
    Task<IReadOnlyList<MailSummary>> ListAsync(CancellationToken cancellationToken);

    Task<MailContent> ReadAsync(MailSummary mail, CancellationToken cancellationToken);

    Task MoveAsync(MailSummary mail, MailTarget target, CancellationToken cancellationToken);

    /// <summary>Moves every mail of the "not recognized" folder back to the source folder; returns the moved mails.</summary>
    Task<IReadOnlyList<MailSummary>> RestoreUnrecognizedAsync(CancellationToken cancellationToken);
}

/// <summary>Where a mail goes after it was looked at.</summary>
public enum MailTarget
{
    Processed,
    Unrecognized,
}

/// <summary>Envelope data of a mail; <c>Id</c> identifies it within the session's folder.</summary>
public sealed record MailSummary(string Id, string? MessageId, string? From, string Subject, DateTimeOffset Date);

/// <summary>A mail's content: the plain text (from the HTML part when there is no text part, links kept) and the HTML.</summary>
public sealed record MailContent(MailSummary Summary, string Text, string? Html);

/// <summary>The mailbox could not be reached or used. The message never contains credentials.</summary>
public sealed class MailboxException(string message, Exception? innerException = null) : Exception(message, innerException);
