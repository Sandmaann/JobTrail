using JobTrail.Domain.Common;

namespace JobTrail.Domain.Search;

public sealed record SearchProfileDetails(
    IReadOnlyList<string> SearchTerms,
    string? Location,
    int? RadiusKm,
    IReadOnlyList<string> RequiredWords,
    IReadOnlyList<string> ExcludedWords,
    string? Profile);

/// <summary>
/// What the worker searches for and how postings are filtered and scored. There is one profile per installation.
/// </summary>
public sealed class SearchProfile : Entity
{
    public const int MaxRadiusKm = 200;
    public const int MaxWords = 50;
    public const int MaxWordLength = 100;
    public const int MaxProfileLength = 5000;

    public SearchProfile(SearchProfileDetails details) => Update(details);

    private SearchProfile()
    {
    }

    /// <summary>Terms sent to the job sources, e.g. "Backend Developer". Each term is one search.</summary>
    public IReadOnlyList<string> SearchTerms { get; private set; } = [];

    /// <summary>Place or postcode the radius is measured from.</summary>
    public string? Location { get; private set; }

    public int? RadiusKm { get; private set; }

    /// <summary>At least one of these words must occur in a posting.</summary>
    public IReadOnlyList<string> RequiredWords { get; private set; } = [];

    /// <summary>Postings with any of these words are dismissed without scoring.</summary>
    public IReadOnlyList<string> ExcludedWords { get; private set; } = [];

    /// <summary>Free text for the AI: what I want, what I can, what I do not want.</summary>
    public string? Profile { get; private set; }

    public SearchProfileDetails Details => new(SearchTerms, Location, RadiusKm, RequiredWords, ExcludedWords, Profile);

    public void Update(SearchProfileDetails details)
    {
        SearchTerms = Words(details.SearchTerms, "Search terms");
        Location = Guard.Optional(details.Location);
        RadiusKm = Guard.Range(details.RadiusKm, 0, MaxRadiusKm, "Radius");
        RequiredWords = Words(details.RequiredWords, "Required words");
        ExcludedWords = Words(details.ExcludedWords, "Excluded words");
        Profile = Guard.Optional(details.Profile);
        if (Profile is { Length: > MaxProfileLength })
        {
            throw new DomainException(DomainErrorCodes.OutOfRange, $"Profile must be at most {MaxProfileLength} characters.");
        }
    }

    /// <summary>Trimmed, without empty entries and case-insensitive duplicates, in the given order.</summary>
    private static List<string> Words(IReadOnlyList<string>? words, string field)
    {
        var result = (words ?? [])
            .Select(w => w?.Trim())
            .OfType<string>()
            .Where(w => w.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (result.Count > MaxWords || result.Any(w => w.Length > MaxWordLength))
        {
            throw new DomainException(
                DomainErrorCodes.OutOfRange, $"{field}: at most {MaxWords} entries of at most {MaxWordLength} characters.");
        }

        return result;
    }
}
