using JobTrail.Domain.ServerLogs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JobTrail.Infrastructure.Persistence.Configurations;

internal sealed class ServerLogEntryConfiguration : IEntityTypeConfiguration<ServerLogEntry>
{
    public void Configure(EntityTypeBuilder<ServerLogEntry> builder)
    {
        builder.ToTable("ServerLogEntries");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.CreatedAt).AsSortableTimestamp();
        builder.Property(e => e.Level).HasConversion<string>();
        builder.Property(e => e.Source).HasConversion<string>();
        builder.Property(e => e.Category).IsRequired();
        builder.Property(e => e.Message).IsRequired();
        builder.HasIndex(e => e.CreatedAt);
    }
}
