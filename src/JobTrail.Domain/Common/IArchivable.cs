namespace JobTrail.Domain.Common;

/// <summary>
/// Archiving is the normal way to remove something from the current views; archived data stays for history and statistics.
/// Deleting is reserved for entries that were wrong.
/// </summary>
public interface IArchivable
{
    DateTimeOffset? ArchivedAt { get; }

    bool IsArchived { get; }

    /// <summary>Archives the entity. Archiving an archived entity keeps the original date.</summary>
    void Archive(DateTimeOffset now);

    void Restore();
}
