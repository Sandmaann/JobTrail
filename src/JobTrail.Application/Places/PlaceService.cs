using System.Text.RegularExpressions;
using JobTrail.Application.Sources;
using JobTrail.Domain.Search;

namespace JobTrail.Application.Places;

/// <summary>
/// Reads places from the free-text locations of postings and the search profile, for distances and states. Places it does
/// not know are left out; with no known place there is no distance and no state, and nothing is filtered.
/// </summary>
public sealed partial class PlaceService(IPlaceDirectory directory)
{
    private const double EarthRadiusKm = 6371.0;

    /// <summary>
    /// The known places in a location such as "Mülheim (Ruhr)", "44137 Dortmund" or "Bonn, Augsburg + 7 weitere",
    /// in the order they are written, without duplicates.
    /// </summary>
    public IReadOnlyList<Place> Resolve(string? location)
    {
        if (string.IsNullOrWhiteSpace(location))
        {
            return [];
        }

        var places = new List<Place>();
        foreach (var part in Separators().Split(MorePlaces().Replace(location, " ")))
        {
            var name = PostalCode().Replace(part, string.Empty).Trim(' ', '.', '-', '–');
            if (name.Length < 2
                || (directory.Find(name) ?? (BaseName(name) is { } baseName ? directory.Find(baseName) : null)) is not { } place
                || places.Contains(place))
            {
                continue;
            }

            places.Add(place);
        }

        return places;
    }

    /// <summary>Distance in km from the first place of <paramref name="from"/> to the nearest place of <paramref name="to"/>.</summary>
    public double? DistanceKm(string? from, string? to)
    {
        if (Resolve(from) is not [var origin, ..])
        {
            return null;
        }

        var targets = Resolve(to);
        return targets.Count == 0 ? null : targets.Min(t => Haversine(origin, t));
    }

    /// <summary>The states of the places in a location, e.g. "NRW" or "BY, BW"; at most three, null if none is known.</summary>
    public string? States(string? location)
    {
        var states = Resolve(location).Select(p => p.State).Distinct().Take(3).ToList();
        return states.Count == 0 ? null : string.Join(", ", states);
    }

    /// <summary>
    /// The posting with a computed distance from the search place when its source gave none, so the radius filter applies.
    /// Postings that mention remote work anywhere keep no distance: whether they fit is left to the scoring.
    /// </summary>
    public SourcePosting WithDistance(SourcePosting posting, SearchProfile profile)
    {
        if (posting.DistanceKm is not null || profile.RadiusKm is null
            || MentionsRemote(posting.Remote) || MentionsRemote(posting.Title) || MentionsRemote(posting.Description))
        {
            return posting;
        }

        return DistanceKm(profile.Location, posting.Location) is { } distance ? posting with { DistanceKm = distance } : posting;
    }

    /// <summary>"Garching" for "Garching bei München", "Halle" for "Halle (Saale)"; null when there is no addition.</summary>
    public static string? BaseName(string name)
    {
        var match = Addition().Match(name);
        return match.Success && match.Index > 1 ? name[..match.Index].Trim() : null;
    }

    /// <summary>True when the text mentions remote work, home office or mobile work.</summary>
    public static bool MentionsRemote(string? text) => text is not null && RemoteWords().IsMatch(text);

    private static double Haversine(Place a, Place b)
    {
        static double Radians(double degrees) => degrees * Math.PI / 180;
        var dLat = Radians(b.Latitude - a.Latitude);
        var dLon = Radians(b.Longitude - a.Longitude);
        var h = Math.Pow(Math.Sin(dLat / 2), 2)
            + Math.Cos(Radians(a.Latitude)) * Math.Cos(Radians(b.Latitude)) * Math.Pow(Math.Sin(dLon / 2), 2);
        return 2 * EarthRadiusKm * Math.Asin(Math.Min(1, Math.Sqrt(h)));
    }

    [GeneratedRegex(@"\s(?:bei|b\.|an der|a\. ?d\.|am|im|in der|in|ob der|vor der)\s|\s?\(", RegexOptions.IgnoreCase)]
    private static partial Regex Addition();

    [GeneratedRegex(@"[,;/|]|\s[-–]\s|\s(?:und|oder|or|and)\s", RegexOptions.IgnoreCase)]
    private static partial Regex Separators();

    [GeneratedRegex(@"(?:\+|und)\s*\d+\s*(?:weitere\w*|more|others?)(?:\s+(?:Orte|Standorte))?", RegexOptions.IgnoreCase)]
    private static partial Regex MorePlaces();

    [GeneratedRegex(@"\b\d{5}\b|\bD-(?=\d)")]
    private static partial Regex PostalCode();

    [GeneratedRegex(@"remote|home[\s-]?office|mobile[ns]?\s+arbeiten|mobiles\s+arbeiten|telearbeit|ortsunabhängig", RegexOptions.IgnoreCase)]
    private static partial Regex RemoteWords();
}
