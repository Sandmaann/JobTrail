using JobTrail.Domain.Ai;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JobTrail.Infrastructure.Persistence.Configurations;

internal sealed class AiCallLogConfiguration : IEntityTypeConfiguration<AiCallLog>
{
    public void Configure(EntityTypeBuilder<AiCallLog> builder)
    {
        builder.ToTable("AiCallLogs");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).ValueGeneratedNever();
        builder.Property(l => l.CreatedAt).AsSortableTimestamp();
        builder.Property(l => l.Purpose).IsRequired();
        builder.Property(l => l.Provider).IsRequired();
        builder.Property(l => l.Model).IsRequired();
        builder.Property(l => l.Instructions).IsRequired();
        builder.Property(l => l.Input).IsRequired();
        builder.HasIndex(l => l.CreatedAt);
    }
}
