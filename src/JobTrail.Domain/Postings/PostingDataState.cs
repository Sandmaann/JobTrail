namespace JobTrail.Domain.Postings;

/// <summary>
/// How complete the information of a posting is. Sources that deliver only part of a posting (alert mails, Adzuna) start as
/// <see cref="Pending"/> until the web research has run; "not researched yet" is never shown as "nothing found".
/// </summary>
public enum PostingDataState
{
    /// <summary>The full text came from the source, or the posting was entered or captured by hand.</summary>
    NotRequired = 0,

    /// <summary>Only a short text from the source; the research has not run yet.</summary>
    Pending = 1,

    /// <summary>The original posting was found on the web and its full text taken.</summary>
    Found = 2,

    /// <summary>No original found; only the source's information, which looks plausible.</summary>
    NotFound = 3,

    /// <summary>The information does not fit together, or does not match the page that was found.</summary>
    Contradictory = 4,
}
