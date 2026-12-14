using JobTrail.Domain.Common;

namespace JobTrail.Domain.Postings;

/// <summary>Where and when a posting was found.</summary>
public sealed class Sighting : Entity
{
    internal Sighting(Guid jobPostingId, string source, string? url, DateTimeOffset seenAt, string? rawData, string? externalId)
    {
        JobPostingId = jobPostingId;
        Source = Guard.Required(source, "Source");
        Url = Guard.WebUrl(url, "URL");
        SeenAt = seenAt;
        RawData = Guard.Optional(rawData);
        ExternalId = Guard.Optional(externalId);
    }

    private Sighting()
    {
    }

    public Guid JobPostingId { get; private set; }

    /// <summary>E.g. "Manual", "LinkedIn", "Bundesagentur".</summary>
    public string Source { get; private set; } = string.Empty;

    public string? Url { get; private set; }

    public DateTimeOffset SeenAt { get; private set; }

    /// <summary>ID of the posting at the source, if the source has one. Unique per source.</summary>
    public string? ExternalId { get; private set; }

    /// <summary>Raw data from the source as JSON, if any.</summary>
    public string? RawData { get; private set; }
}
