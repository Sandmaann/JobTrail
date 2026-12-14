using System.ComponentModel.DataAnnotations;

namespace JobTrail.Infrastructure.Sources.Bundesagentur;

/// <summary>Settings of the Bundesagentur für Arbeit job search (section <c>Sources:Bundesagentur</c>).</summary>
public sealed class BundesagenturOptions
{
    public const string SectionName = "Sources:Bundesagentur";

    public bool Enabled { get; set; } = true;

    [Required]
    [Url]
    public string BaseUrl { get; set; } = "https://rest.arbeitsagentur.de/jobboerse/jobsuche-service";

    /// <summary>
    /// The public key the Bundesagentur's own job search web app uses; not a secret. Configurable in case it changes.
    /// </summary>
    [Required(AllowEmptyStrings = false)]
    public string ApiKey { get; set; } = "jobboerse-jobsuche";

    /// <summary>Most postings per search term and run.</summary>
    [Range(1, 500)]
    public int MaxResultsPerTerm { get; set; } = 100;

    /// <summary>Only postings published within this many days.</summary>
    [Range(1, 100)]
    public int PublishedWithinDays { get; set; } = 14;

    /// <summary>Pause between two requests, to keep the load on the service low.</summary>
    [Range(0, 10_000)]
    public int DelayMilliseconds { get; set; } = 1000;

    /// <summary>Load the full description of new postings (one request per new posting).</summary>
    public bool LoadDetails { get; set; } = true;
}
