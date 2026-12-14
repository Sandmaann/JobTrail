namespace JobTrail.Domain.Postings;

/// <summary>Why a fetched posting was dismissed without scoring.</summary>
public enum FilterReason
{
    /// <summary>An excluded word of the search profile occurs; the detail is the word.</summary>
    ExcludedWord = 0,

    /// <summary>None of the required words of the search profile occurs.</summary>
    MissingRequiredWord = 1,

    /// <summary>The source reports a distance beyond the radius; the detail is the distance in km.</summary>
    OutsideRadius = 2,
}

/// <summary>A filter decision: the reason and, depending on it, the word or distance.</summary>
public sealed record PostingFilter(FilterReason Reason, string? Detail = null);
