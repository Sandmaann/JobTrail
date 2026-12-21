using System.Text.RegularExpressions;

namespace JobTrail.Application.Mail;

/// <summary>
/// Whether a mail may go to the AI: its sender, or for a forwarded mail the original sender in the forwarded header
/// ("From:" / "Von:" lines in the text), is on the allowlist. Entries are addresses or domains (matching subdomains).
/// A sender on an alias domain (Proton Pass) also counts by the original address its reverse alias names.
/// </summary>
public static partial class SenderAllowlist
{
    private const string AtMarker = "_at_";

    public static bool IsAllowed(string? sender, string text, IReadOnlyList<string> allowed, IReadOnlyList<string> aliasDomains) =>
        Matches(sender, allowed, aliasDomains) || ForwardedSenders(text).Any(s => Matches(s, allowed, aliasDomains));

    public static bool Matches(string? address, IReadOnlyList<string> allowed, IReadOnlyList<string> aliasDomains) =>
        Matches(address, allowed) || AliasOriginals(address, aliasDomains).Any(original => Matches(original, allowed));

    public static bool Matches(string? address, IReadOnlyList<string> allowed)
    {
        if (string.IsNullOrWhiteSpace(address) || !address.Contains('@'))
        {
            return false;
        }

        var normalized = address.Trim().ToLowerInvariant();
        var domain = normalized[(normalized.LastIndexOf('@') + 1)..];
        return allowed.Any(entry => entry.Contains('@')
            ? entry == normalized
            : domain == entry || domain.EndsWith("." + entry, StringComparison.Ordinal));
    }

    /// <summary>
    /// The original addresses a reverse alias may stand for. Proton Pass writes "jobs@mail.example.com" as
    /// "jobs_at_mail_example_com_abcde@passmail.net": the local part, "_at_", the domain with "_" for ".", and a random
    /// suffix. As "_at_" can also be a domain label (".at") and the suffix might be missing, every reading is returned.
    /// </summary>
    public static IEnumerable<string> AliasOriginals(string? address, IReadOnlyList<string> aliasDomains)
    {
        if (string.IsNullOrWhiteSpace(address) || address.Count(c => c == '@') != 1)
        {
            yield break;
        }

        var normalized = address.Trim().ToLowerInvariant();
        var at = normalized.IndexOf('@');
        var local = normalized[..at];
        var domain = normalized[(at + 1)..];
        if (!aliasDomains.Any(a => domain == a || domain.EndsWith("." + a, StringComparison.Ordinal)))
        {
            yield break;
        }

        for (var i = local.IndexOf(AtMarker, StringComparison.Ordinal); i > 0; i = local.IndexOf(AtMarker, i + 1, StringComparison.Ordinal))
        {
            var original = local[..i];
            var labels = local[(i + AtMarker.Length)..].Split('_');
            if (labels.Length > 2)
            {
                yield return $"{original}@{string.Join('.', labels[..^1])}";
            }

            if (labels.Length > 1)
            {
                yield return $"{original}@{string.Join('.', labels)}";
            }
        }
    }

    /// <summary>Addresses in "From:" / "Von:" header lines of forwarded mails, in the first part of the text.</summary>
    public static IEnumerable<string> ForwardedSenders(string text)
    {
        var head = text.Length > 5000 ? text[..5000] : text;
        return ForwardedFrom().Matches(head).Select(m => m.Groups["address"].Value);
    }

    [GeneratedRegex(@"^[>\s*]*(?:From|Von|De|Absender)\s*:\s*\**[^\n]*?(?<address>[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,})", RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex ForwardedFrom();
}
