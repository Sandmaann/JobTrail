using System.ComponentModel.DataAnnotations;

namespace JobTrail.Infrastructure.Sources.Adzuna;

/// <summary>Settings of the Adzuna job search API (section <c>Sources:Adzuna</c>).</summary>
public sealed class AdzunaOptions
{
    public const string SectionName = "Sources:Adzuna";

    public bool Enabled { get; set; } = true;

    /// <summary>App ID from developer.adzuna.com. Set only through the environment; without it the source is off.</summary>
    public string? AppId { get; set; }

    /// <summary>App key from developer.adzuna.com. Secret: set only through the environment (<c>Sources__Adzuna__AppKey</c>).</summary>
    public string? AppKey { get; set; }

    /// <summary>Base URL including the country, e.g. <c>…/jobs/de</c>.</summary>
    [Required]
    [Url]
    public string BaseUrl { get; set; } = "https://api.adzuna.com/v1/api/jobs/de";

    /// <summary>Most postings per search term and run.</summary>
    [Range(1, 500)]
    public int MaxResultsPerTerm { get; set; } = 100;

    /// <summary>Only postings published within this many days.</summary>
    [Range(1, 100)]
    public int PublishedWithinDays { get; set; } = 14;

    /// <summary>Pause between two requests.</summary>
    [Range(0, 10_000)]
    public int DelayMilliseconds { get; set; } = 1000;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(AppId) && !string.IsNullOrWhiteSpace(AppKey);
}
