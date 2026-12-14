using JobTrail.Domain.Budgets;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JobTrail.Infrastructure.Persistence.Configurations;

internal sealed class AiBudgetDayConfiguration : IEntityTypeConfiguration<AiBudgetDay>
{
    public void Configure(EntityTypeBuilder<AiBudgetDay> builder)
    {
        builder.ToTable("AiBudgetDays");
        builder.HasKey(d => new { d.Day, d.Kind });
        builder.Property(d => d.Kind).HasConversion<string>().HasMaxLength(30);
    }
}
