using JobTrail.Application.Persistence;
using JobTrail.Domain.Common;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace JobTrail.Infrastructure.Persistence.Configurations;

internal static class ConfigurationExtensions
{
    /// <summary>
    /// SQLite cannot compare or sort DateTimeOffset stored as text; storing it as a number keeps such queries translatable.
    /// </summary>
    public static PropertyBuilder<DateTimeOffset> AsSortableTimestamp(this PropertyBuilder<DateTimeOffset> property) =>
        property.HasConversion(new DateTimeOffsetToBinaryConverter());

    public static PropertyBuilder<DateTimeOffset?> AsSortableTimestamp(this PropertyBuilder<DateTimeOffset?> property) =>
        property.HasConversion(new DateTimeOffsetToBinaryConverter());

    /// <summary>Hides archived records unless a query uses <see cref="ArchivedFilter.IncludeArchived{T}(IQueryable{T})"/>.</summary>
    public static void HasArchivedFilter<T>(this EntityTypeBuilder<T> builder)
        where T : class, IArchivable =>
        builder.HasQueryFilter(ArchivedFilter.Name, e => e.ArchivedAt == null);
}
