using JobTrail.Domain.Common;

namespace JobTrail.Domain.Mail;

/// <summary>
/// Settings of the alert mail source kept in the database (one row). <see cref="AllowedSenders"/> are addresses
/// ("jobs@example.com") or domains ("example.com", also matching subdomains); only mails from them go to the AI.
/// <see cref="AliasDomains"/> are domains of alias services (Proton Pass) whose reverse aliases name the original sender.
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

    /// <summary>Domains of Proton Pass reverse aliases, used until the list is changed.</summary>
    public static readonly IReadOnlyList<string> DefaultAliasDomains =
    [
        "passmail.net",
        "passmail.com",
        "passinbox.com",
        "passfwd.com",
    ];

    public MailSettings(IEnumerable<string> allowedSenders, IEnumerable<string>? aliasDomains = null)
    {
        Id = Guid.NewGuid();
        Update(allowedSenders, aliasDomains ?? DefaultAliasDomains);
    }

    private MailSettings()
    {
    }

    public Guid Id { get; private set; }

    public IReadOnlyList<string> AllowedSenders { get; private set; } = [];

    public IReadOnlyList<string> AliasDomains { get; private set; } = [];

    /// <summary>When the user asked to read the mails in the "not recognized" folder again; null when nothing is pending.</summary>
    public DateTimeOffset? ReprocessRequestedAt { get; private set; }

    public void Update(IEnumerable<string> allowedSenders, IEnumerable<string> aliasDomains)
    {
        var senders = Normalize(allowedSenders);
        var aliases = Normalize(aliasDomains);
        if (aliases.FirstOrDefault(a => a.Contains('@')) is { } address)
        {
            throw new DomainException(DomainErrorCodes.InvalidValue, $"'{address}' is not a domain.");
        }

        AllowedSenders = senders;
        AliasDomains = aliases;
    }

    /// <summary>Asks the worker to read the "not recognized" mails again; a pending request keeps its time.</summary>
    public void RequestReprocess(DateTimeOffset now) => ReprocessRequestedAt ??= now;

    public void ClearReprocessRequest() => ReprocessRequestedAt = null;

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
