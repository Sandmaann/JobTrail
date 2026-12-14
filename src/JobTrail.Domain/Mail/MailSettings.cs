using JobTrail.Domain.Common;

namespace JobTrail.Domain.Mail;

/// <summary>
/// Settings of the alert mail source kept in the database (one row). <see cref="AllowedSenders"/> are addresses
/// ("jobs@example.com") or domains ("example.com", also matching subdomains); only mails from them go to the AI.
/// </summary>
public sealed class MailSettings
{
    public const int MaxSenders = 100;
    public const int SenderMaxLength = 200;

    /// <summary>Senders of the common job alert mails, used until the list is changed.</summary>
    public static readonly IReadOnlyList<string> DefaultSenders =
    [
        "arbeitsagentur.de",
        "glassdoor.com",
        "glassdoor.de",
        "indeed.com",
        "indeed.de",
        "jobware.de",
        "kimeta.de",
        "linkedin.com",
        "monster.de",
        "stellenanzeigen.de",
        "stepstone.de",
        "xing.com",
    ];

    public MailSettings(IEnumerable<string> allowedSenders)
    {
        Id = Guid.NewGuid();
        Update(allowedSenders);
    }

    private MailSettings()
    {
    }

    public Guid Id { get; private set; }

    public IReadOnlyList<string> AllowedSenders { get; private set; } = [];

    public void Update(IEnumerable<string> allowedSenders) => AllowedSenders = Normalize(allowedSenders);

    /// <summary>Lower case, without a leading "@" or "*.", without duplicates; each entry must look like a domain or an address.</summary>
    public static IReadOnlyList<string> Normalize(IEnumerable<string> senders)
    {
        var result = new List<string>();
        foreach (var raw in senders)
        {
            var sender = raw.Trim().ToLowerInvariant().TrimStart('@');
            if (sender.StartsWith("*.", StringComparison.Ordinal))
            {
                sender = sender[2..];
            }

            if (sender.Length == 0 || result.Contains(sender))
            {
                continue;
            }

            var domain = sender[(sender.IndexOf('@') + 1)..];
            if (sender.Length > SenderMaxLength || !domain.Contains('.') || domain.StartsWith('.') || domain.EndsWith('.')
                || sender.Count(c => c == '@') > 1 || sender.Any(char.IsWhiteSpace))
            {
                throw new DomainException(DomainErrorCodes.InvalidValue, $"'{raw.Trim()}' is not a mail address or domain.");
            }

            result.Add(sender);
        }

        return result.Count > MaxSenders
            ? throw new DomainException(DomainErrorCodes.OutOfRange, $"At most {MaxSenders} senders.")
            : result;
    }
}
