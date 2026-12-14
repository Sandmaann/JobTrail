using JobTrail.Domain.Scoring;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JobTrail.Infrastructure.Persistence.Configurations;

internal sealed class ScoringDayConfiguration : IEntityTypeConfiguration<ScoringDay>
{
    public void Configure(EntityTypeBuilder<ScoringDay> builder)
    {
        builder.ToTable("ScoringDays");
        builder.HasKey(d => d.Day);
        builder.Property(d => d.Day).ValueGeneratedNever();
    }
}
