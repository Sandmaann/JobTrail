using JobTrail.Domain.Search;

namespace JobTrail.Application.Sources;

/// <summary>
/// A posting as a job source delivers it, mapped to the internal fields. <c>RawData</c> is the source's own JSON for the
/// posting; <c>DistanceKm</c> is the distance from the search location when the source reports one.
/// <c>NeedsResearch</c> is true when the source delivers only part of the posting (e.g. a shortened description), so new
/// postings wait for the web research.
/// </summary>
public sealed record SourcePosting(
    string ExternalId,
    string Title,
    string CompanyName,
    string? Url = null,
    string? Location = null,
    string? Remote = null,
    string? Salary = null,
    string? Description = null,
    double? DistanceKm = null,
    string? RawData = null,
    bool NeedsResearch = false);

/// <summary>
/// A job source (one per API). Implementations search with the profile, keep within the source's terms of use (page size,
/// delays) and throw on errors; the caller records the failure and continues with the next source.
/// </summary>
public interface IJobSourceProvider
{
    /// <summary>Stored as the sighting's source, e.g. "Bundesagentur".</summary>
    string Name { get; }

    /// <summary>False when switched off or not configured (e.g. missing API key).</summary>
    bool IsEnabled { get; }

    Task<IReadOnlyList<SourcePosting>> FetchAsync(SearchProfile profile, CancellationToken cancellationToken);

    /// <summary>
    /// Completes a posting that is not known yet, e.g. loads the full description; called only for new postings to keep
    /// requests to the source low. Should not throw: on failure, return the posting as it is.
    /// </summary>
    Task<SourcePosting> LoadDetailsAsync(SourcePosting posting, CancellationToken cancellationToken) => Task.FromResult(posting);
}

/// <summary>The last fetch of a source, for the settings page.</summary>
public sealed record FetchRunSummary(
    string Source,
    DateTimeOffset StartedAt,
    DateTimeOffset? FinishedAt,
    int Fetched,
    int New,
    int Filtered,
    string? Error);
