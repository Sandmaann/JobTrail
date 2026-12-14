using System.ComponentModel.DataAnnotations;

namespace JobTrail.Application.Research;

/// <summary>Settings of the web research of postings (section <c>Research</c>).</summary>
public sealed class ResearchOptions
{
    public const string SectionName = "Research";

    /// <summary>
    /// Job portals the research never searches or reads, so only employer pages are used and no portal is scraped. Each
    /// entry is a domain without scheme; subdomains are covered.
    /// </summary>
    public static readonly IReadOnlyList<string> DefaultBlockedDomains =
    [
        "absolventa.de",
        "adzuna.de",
        "arbeitsagentur.de",
        "careerjet.de",
        "experteer.de",
        "get-in-it.de",
        "glassdoor.com",
        "glassdoor.de",
        "hokify.de",
        "indeed.com",
        "indeed.de",
        "jobleads.com",
        "jobninja.com",
        "jobrapido.com",
        "jobs.de",
        "jobvector.de",
        "jobware.de",
        "jooble.org",
        "kimeta.de",
        "kununu.com",
        "linkedin.com",
        "meinestadt.de",
        "monster.de",
        "stellenanzeigen.de",
        "stepstone.de",
        "talent.com",
        "xing.com",
        "yourfirm.de",
    ];

    /// <summary>Replaces the default list when set (e.g. <c>Research__BlockedDomains__0</c>).</summary>
    public string[]? BlockedDomains { get; set; }

    /// <summary>Upper limit of web searches per posting; each search costs about one cent.</summary>
    [Range(1, 20)]
    public int MaxSearches { get; set; } = 5;

    public IReadOnlyList<string> EffectiveBlockedDomains =>
        BlockedDomains is { Length: > 0 } domains
            ? [.. domains.Select(d => d.Trim().ToLowerInvariant()).Where(d => d.Length > 0).Distinct()]
            : DefaultBlockedDomains;

    /// <summary>True when the link points to a blocked domain or one of its subdomains.</summary>
    public bool IsBlocked(Uri url)
    {
        var host = url.Host.ToLowerInvariant();
        return EffectiveBlockedDomains.Select(d => d.Split('/')[0])
            .Any(d => host == d || host.EndsWith("." + d, StringComparison.Ordinal));
    }
}
