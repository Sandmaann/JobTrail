using System.Globalization;
using System.Text.RegularExpressions;
using JobTrail.Domain.Postings;
using JobTrail.Domain.Search;

namespace JobTrail.Application.Sources;

/// <summary>
/// The filters without AI that run before scoring. Words match case-insensitively as whole words or word beginnings
/// ("Praktikum" also matches "Praktikumsstelle", not "Pflichtpraktikum"), in title and description. Mail addresses and links
/// are left out, so ".NET" does not match "info@firma.net".
/// </summary>
public static partial class PostingFilters
{
    /// <summary>The first filter the posting fails, or null when it passes all.</summary>
    public static PostingFilter? Check(SourcePosting posting, SearchProfile profile)
    {
        var text = AddressOrLink().Replace($"{posting.Title}\n{posting.Description}", " ");
        if (profile.ExcludedWords.FirstOrDefault(word => Contains(text, word)) is { } excluded)
        {
            return new PostingFilter(FilterReason.ExcludedWord, excluded);
        }

        if (profile.RequiredWords.Count > 0 && !profile.RequiredWords.Any(word => Contains(text, word)))
        {
            return new PostingFilter(FilterReason.MissingRequiredWord);
        }

        if (profile.RadiusKm is { } radius && posting.DistanceKm is { } distance && distance > radius)
        {
            return new PostingFilter(FilterReason.OutsideRadius, Math.Round(distance).ToString(CultureInfo.InvariantCulture));
        }

        return null;
    }

    /// <summary>True when <paramref name="word"/> starts a word in <paramref name="text"/> and ends at a word end or inside a word.</summary>
    public static bool Contains(string text, string word)
    {
        for (var i = text.IndexOf(word, StringComparison.OrdinalIgnoreCase); i >= 0; i = text.IndexOf(word, i + 1, StringComparison.OrdinalIgnoreCase))
        {
            if (i == 0 || !char.IsLetterOrDigit(text[i - 1]) || !char.IsLetterOrDigit(word[0]))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>A mail address, or a link starting with a scheme or <c>www.</c>.</summary>
    [GeneratedRegex(@"[\w.%+-]+@[\w-]+(?:\.[\w-]+)+|\b(?:https?://|www\.)\S+", RegexOptions.IgnoreCase)]
    private static partial Regex AddressOrLink();
}
