using System.Text;
using System.Text.RegularExpressions;

namespace JobTrail.Domain.Postings;

/// <summary>
/// When two postings of the same company are the same job: the titles are equal after <see cref="NormalizeTitle"/>,
/// and the places are equal after <see cref="NormalizePlace"/> (a missing place matches any place).
/// </summary>
public static partial class PostingMatch
{
    public static bool IsSameJob(string title, string? place, string otherTitle, string? otherPlace)
    {
        if (NormalizeTitle(title) != NormalizeTitle(otherTitle))
        {
            return false;
        }

        var a = NormalizePlace(place);
        var b = NormalizePlace(otherPlace);
        return a.Length == 0 || b.Length == 0 || a == b;
    }

    /// <summary>
    /// Lower case, without gender notes such as "(m/w/d)", "(all genders)" or "(gn)", with gender forms such as
    /// "Entwickler:in", "Entwickler*in", "Entwickler/-in" reduced to the base word, punctuation as spaces, single spaces.
    /// </summary>
    public static string NormalizeTitle(string title)
    {
        var text = title.ToLowerInvariant();
        text = GenderNote().Replace(text, " ");
        text = GenderSuffix().Replace(text, string.Empty);
        return Words(text);
    }

    /// <summary>Lower case, without postcodes and punctuation, single spaces: "10115 Berlin" and "Berlin" are equal.</summary>
    public static string NormalizePlace(string? place) =>
        place is null ? string.Empty : Words(Digits().Replace(place.ToLowerInvariant(), " "));

    private static string Words(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            builder.Append(char.IsLetterOrDigit(c) ? c : ' ');
        }

        return string.Join(' ', builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    // "(m/w/d)", "m/w/d", "(w/m/d)", "(d/m/w)", "(m/f/d)", "(all genders)", "(gn)", "(m/w/x)" …
    [GeneratedRegex(@"\(?\b(?:[mwfdx]\s*/\s*){1,3}[mwfdx]\b\)?|\((?:all genders?|gn\*?|w/m|m/w|m/f|f/m)\)")]
    private static partial Regex GenderNote();

    // "entwickler:in", "entwickler*in", "entwickler_in", "entwickler/-in", "entwickler/in", "entwickler(in)"
    [GeneratedRegex(@"(?<=\p{L})(?:[:*_]in(?:nen)?|/-?in(?:nen)?|\(in(?:nen)?\))(?=\P{L}|$)")]
    private static partial Regex GenderSuffix();

    [GeneratedRegex(@"\d+")]
    private static partial Regex Digits();
}
