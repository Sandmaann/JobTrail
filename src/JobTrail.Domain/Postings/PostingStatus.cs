namespace JobTrail.Domain.Postings;

/// <summary>
/// Inbox status of a posting. Postings found by the worker start as <see cref="New"/>; postings entered by hand,
/// captured or imported start as <see cref="Interesting"/>. Any status can be changed to any other.
/// </summary>
public enum PostingStatus
{
    New = 0,
    Interesting = 1,
    Dismissed = 2,
}
