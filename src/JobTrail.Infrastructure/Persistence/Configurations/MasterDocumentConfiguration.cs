using JobTrail.Domain.Documents;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JobTrail.Infrastructure.Persistence.Configurations;

internal sealed class MasterDocumentConfiguration : IEntityTypeConfiguration<MasterDocument>
{
    public void Configure(EntityTypeBuilder<MasterDocument> builder)
    {
        builder.ToTable("MasterDocuments");
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).ValueGeneratedNever();
        builder.Property(d => d.Name).IsRequired();
        builder.Property(d => d.Kind).HasConversion<string>();
        builder.Property(d => d.CreatedAt).AsSortableTimestamp();
        builder.Ignore(d => d.CurrentVersion);
        builder.HasMany(d => d.Versions).WithOne().HasForeignKey(v => v.MasterDocumentId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(d => d.Versions).AutoInclude();
    }
}

internal sealed class MasterDocumentVersionConfiguration : IEntityTypeConfiguration<MasterDocumentVersion>
{
    public void Configure(EntityTypeBuilder<MasterDocumentVersion> builder)
    {
        builder.ToTable("MasterDocumentVersions");
        builder.HasKey(v => v.Id);
        builder.Property(v => v.Id).ValueGeneratedNever();
        builder.Property(v => v.FileName).IsRequired();
        builder.Property(v => v.StoredPath).IsRequired();
        builder.Property(v => v.ContentType).IsRequired();
        builder.Property(v => v.Sha256).IsRequired();
        builder.Property(v => v.UploadedAt).AsSortableTimestamp();
        builder.HasIndex(v => new { v.MasterDocumentId, v.Number }).IsUnique();
    }
}
