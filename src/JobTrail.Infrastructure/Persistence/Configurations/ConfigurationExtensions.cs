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
}
