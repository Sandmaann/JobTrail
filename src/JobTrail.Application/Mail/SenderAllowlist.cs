using System.Text.RegularExpressions;

namespace JobTrail.Application.Mail;

/// <summary>
/// Whether a mail may go to the AI: its sender, or for a forwarded mail the original sender in the forwarded header
/// ("From:" / "Von:" lines in the text), is on the allowlist. Entries are addresses or domains (matching subdomains).
/// </summary>
public static partial class SenderAllowlist
{
    public static bool IsAllowed(string? sender, string text, IReadOnlyList<string> allowed) =>
        Matches(sender, allowed) || ForwardedSenders(text).Any(s => Matches(s, allowed));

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

    /// <summary>Addresses in "From:" / "Von:" header lines of forwarded mails, in the first part of the text.</summary>
    public static IEnumerable<string> ForwardedSenders(string text)
    {
        var head = text.Length > 5000 ? text[..5000] : text;
        return ForwardedFrom().Matches(head).Select(m => m.Groups["address"].Value);
    }

    [GeneratedRegex(@"^[>\s*]*(?:From|Von|De|Absender)\s*:\s*\**[^\n]*?(?<address>[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,})", RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex ForwardedFrom();
}
