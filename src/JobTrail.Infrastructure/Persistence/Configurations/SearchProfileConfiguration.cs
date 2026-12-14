using JobTrail.Domain.Search;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JobTrail.Infrastructure.Persistence.Configurations;

internal sealed class SearchProfileConfiguration : IEntityTypeConfiguration<SearchProfile>
{
    public void Configure(EntityTypeBuilder<SearchProfile> builder)
    {
        builder.ToTable("SearchProfiles");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.PrimitiveCollection(p => p.SearchTerms).IsRequired();
        builder.PrimitiveCollection(p => p.RequiredWords).IsRequired();
        builder.PrimitiveCollection(p => p.ExcludedWords).IsRequired();
    }
}
