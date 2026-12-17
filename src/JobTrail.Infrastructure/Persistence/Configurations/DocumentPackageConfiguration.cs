using JobTrail.Domain.Applications;
using JobTrail.Domain.Documents;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JobTrail.Infrastructure.Persistence.Configurations;

internal sealed class DocumentPackageConfiguration : IEntityTypeConfiguration<DocumentPackage>
{
    public void Configure(EntityTypeBuilder<DocumentPackage> builder)
    {
        builder.ToTable("DocumentPackages");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.FolderPath).IsRequired();
        builder.Property(p => p.CreatedAt).AsSortableTimestamp();
        builder.Property(p => p.SentAt).AsSortableTimestamp();

        // the records go with the application; the folder stays on disk
        builder.HasOne<JobApplication>().WithMany().HasForeignKey(p => p.ApplicationId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(p => p.Files).WithOne().HasForeignKey(f => f.DocumentPackageId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(p => p.Files).AutoInclude();
    }
}

internal sealed class PackageFileConfiguration : IEntityTypeConfiguration<PackageFile>
{
    public void Configure(EntityTypeBuilder<PackageFile> builder)
    {
        builder.ToTable("PackageFiles");
        builder.HasKey(f => f.Id);
        builder.Property(f => f.Id).ValueGeneratedNever();
        builder.Property(f => f.Kind).HasConversion<string>();
        builder.Property(f => f.FileName).IsRequired();
        builder.Property(f => f.StoredPath).IsRequired();
        builder.Property(f => f.ContentType).IsRequired();
        builder.Property(f => f.Sha256).IsRequired();
        builder.Property(f => f.AddedAt).AsSortableTimestamp();
        builder.HasIndex(f => new { f.DocumentPackageId, f.Position }).IsUnique();
    }
}
