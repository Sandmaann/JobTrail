using JobTrail.Domain.Tokens;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JobTrail.Infrastructure.Persistence.Configurations;

internal sealed class ApiTokenConfiguration : IEntityTypeConfiguration<ApiToken>
{
    public void Configure(EntityTypeBuilder<ApiToken> builder)
    {
        builder.ToTable("ApiTokens");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.Name).HasMaxLength(ApiToken.MaxNameLength);
        builder.Property(t => t.Scope).HasConversion<string>();
        builder.Property(t => t.Hash).HasMaxLength(32);
        builder.HasIndex(t => t.Hash).IsUnique();
        builder.Property(t => t.CreatedAt).AsSortableTimestamp();
        builder.Property(t => t.ExpiresAt).AsSortableTimestamp();
        builder.Property(t => t.LastUsedAt).AsSortableTimestamp();
        builder.Property(t => t.RevokedAt).AsSortableTimestamp();
        builder.PrimitiveCollection(t => t.McpFunctions).IsRequired().ElementType().HasConversion<string>();
        builder.Ignore(t => t.IsRevoked);
    }
}
