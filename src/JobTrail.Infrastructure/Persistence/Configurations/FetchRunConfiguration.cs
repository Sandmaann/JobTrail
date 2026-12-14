using JobTrail.Domain.Sources;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JobTrail.Infrastructure.Persistence.Configurations;

internal sealed class FetchRunConfiguration : IEntityTypeConfiguration<FetchRun>
{
    public void Configure(EntityTypeBuilder<FetchRun> builder)
    {
        builder.ToTable("FetchRuns");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Source).IsRequired();
        builder.Property(r => r.StartedAt).AsSortableTimestamp();
        builder.Property(r => r.FinishedAt).AsSortableTimestamp();
        builder.HasIndex(r => new { r.Source, r.StartedAt });
    }
}
