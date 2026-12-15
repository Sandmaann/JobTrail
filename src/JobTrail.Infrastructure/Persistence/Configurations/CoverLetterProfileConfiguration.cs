using JobTrail.Domain.CoverLetters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JobTrail.Infrastructure.Persistence.Configurations;

internal sealed class CoverLetterProfileConfiguration : IEntityTypeConfiguration<CoverLetterProfile>
{
    public void Configure(EntityTypeBuilder<CoverLetterProfile> builder)
    {
        builder.ToTable("CoverLetterProfiles");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
    }
}
