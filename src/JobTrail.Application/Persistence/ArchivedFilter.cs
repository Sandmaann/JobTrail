using JobTrail.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace JobTrail.Application.Persistence;

/// <summary>Archived records are hidden from queries unless asked for explicitly.</summary>
public static class ArchivedFilter
{
    /// <summary>Name of the query filter configured for every <see cref="IArchivable"/> entity.</summary>
    public const string Name = "Archived";

    /// <summary>
    /// Includes archived records. Like <c>IgnoreQueryFilters</c>, this applies to the <b>whole</b> query, including joined
    /// and sub-queried entity sets: filter those explicitly with <c>ArchivedAt == null</c> where needed.
    /// </summary>
    public static IQueryable<T> IncludeArchived<T>(this IQueryable<T> query)
        where T : class, IArchivable =>
        query.IgnoreQueryFilters([Name]);

    /// <summary>Includes archived records only when <paramref name="include"/> is true.</summary>
    public static IQueryable<T> IncludeArchived<T>(this IQueryable<T> query, bool include)
        where T : class, IArchivable =>
        include ? query.IncludeArchived() : query;
}
