using JobTrail.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JobTrail.Infrastructure.Persistence;

/// <summary>Archived records are hidden from queries unless asked for explicitly.</summary>
public static class ArchivedFilter
{
    public const string Name = "Archived";

    /// <summary>Includes archived records in this query.</summary>
    public static IQueryable<T> IncludeArchived<T>(this IQueryable<T> query)
        where T : class, IArchivable =>
        query.IgnoreQueryFilters([Name]);

    internal static void HasArchivedFilter<T>(this EntityTypeBuilder<T> builder)
        where T : class, IArchivable =>
        builder.HasQueryFilter(Name, e => e.ArchivedAt == null);
}
