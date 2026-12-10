using JobTrail.Domain.Activity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JobTrail.Infrastructure.Persistence.Configurations;

internal sealed class ActivityEntryConfiguration : IEntityTypeConfiguration<ActivityEntry>
{
    public void Configure(EntityTypeBuilder<ActivityEntry> builder)
    {
        builder.ToTable("ActivityEntries");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.CreatedAt).AsSortableTimestamp();
        builder.Property(e => e.Action).HasConversion<string>();
        builder.Property(e => e.Area).HasConversion<string>();
        builder.ComplexCollection(e => e.Changes, changes => changes.ToJson());
        builder.HasIndex(e => e.CreatedAt);
        builder.HasIndex(e => e.ApplicationId);
        builder.HasIndex(e => e.CompanyId);
    }
}
