using System.Text.Json;
using JobTrail.Domain.CoverLetters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JobTrail.Infrastructure.Persistence.Configurations;

internal sealed class CoverLetterLayoutConfiguration : IEntityTypeConfiguration<CoverLetterLayout>
{
    public void Configure(EntityTypeBuilder<CoverLetterLayout> builder)
    {
        builder.ToTable("CoverLetterLayouts");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).ValueGeneratedNever();
        builder.Ignore(l => l.IsComplete);

        // one JSON value: the settings are only read and written as a whole
        builder.Property(l => l.Settings).IsRequired().HasConversion(
            s => JsonSerializer.Serialize(s, JsonSerializerOptions.Default),
            s => JsonSerializer.Deserialize<CoverLetterLayoutSettings>(s, JsonSerializerOptions.Default)!);
        builder.HasMany(l => l.Files).WithOne().HasForeignKey(f => f.CoverLetterLayoutId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(l => l.Files).AutoInclude();
    }
}

internal sealed class CoverLetterLayoutFileConfiguration : IEntityTypeConfiguration<CoverLetterLayoutFile>
{
    public void Configure(EntityTypeBuilder<CoverLetterLayoutFile> builder)
    {
        builder.ToTable("CoverLetterLayoutFiles");
        builder.HasKey(f => f.Id);
        builder.Property(f => f.Id).ValueGeneratedNever();
        builder.Property(f => f.Slot).HasConversion<string>();
        builder.Property(f => f.FileName).IsRequired();
        builder.Property(f => f.StoredPath).IsRequired();
        builder.Property(f => f.UploadedAt).AsSortableTimestamp();
        builder.HasIndex(f => new { f.CoverLetterLayoutId, f.Slot }).IsUnique();
    }
}
