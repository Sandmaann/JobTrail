using System.ComponentModel.DataAnnotations;

namespace JobTrail.Infrastructure.Mail;

/// <summary>
/// The dedicated IMAP mailbox for job alert mails (section <c>Mail:Imap</c>), worker only. Without host, user and
/// password the mail source is off.
/// </summary>
public sealed class MailOptions
{
    public const string SectionName = "Mail:Imap";

    public string? Host { get; set; }

    [Range(1, 65535)]
    public int Port { get; set; } = 993;

    /// <summary><c>Tls</c> (TLS from the start, port 993) or <c>StartTls</c> (port 143). Unencrypted connections are not offered.</summary>
    [AllowedValues("Tls", "StartTls")]
    public string Security { get; set; } = "Tls";

    public string? User { get; set; }

    /// <summary>
    /// Address of the mailbox, shown in the settings for copying; only needed when <see cref="User"/> is not the address.
    /// Empty counts as not set: docker-compose.yml passes it as an empty string when it is not in .env.
    /// </summary>
    [EmailAddress]
    public string? Address
    {
        get;
        set => field = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    /// <summary>Secret: only through the environment (<c>Mail__Imap__Password</c>); ideally an app password.</summary>
    public string? Password { get; set; }

    [Required(AllowEmptyStrings = false)]
    public string SourceFolder { get; set; } = "INBOX";

    /// <summary>Folder path with "/" between levels, whatever separator the server uses.</summary>
    [Required(AllowEmptyStrings = false)]
    public string ProcessedFolder { get; set; } = "JobTrail/Verarbeitet";

    [Required(AllowEmptyStrings = false)]
    public string UnrecognizedFolder { get; set; } = "JobTrail/Nicht erkannt";

    [Range(5, 600)]
    public int TimeoutSeconds { get; set; } = 60;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(Host) && !string.IsNullOrWhiteSpace(User) && !string.IsNullOrWhiteSpace(Password);
}
