using JobTrail.Domain.Companies;
using JobTrail.Domain.Postings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JobTrail.Infrastructure.Persistence.Configurations;

internal sealed class JobPostingConfiguration : IEntityTypeConfiguration<JobPosting>
{
    public void Configure(EntityTypeBuilder<JobPosting> builder)
    {
        builder.ToTable("JobPostings");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Title).IsRequired();
        builder.Property(p => p.CreatedAt).AsSortableTimestamp();
        builder.Property(p => p.ScoredAt).AsSortableTimestamp();
        builder.Property(p => p.Status).HasConversion<string>();
        builder.Property(p => p.FilterReason).HasConversion<string>();
        builder.Ignore(p => p.Filter);
        builder.Property(p => p.DataState).HasConversion<string>();
        builder.Property(p => p.ResearchedAt).AsSortableTimestamp();
        builder.PrimitiveCollection(p => p.SalaryEstimateSources).IsRequired();
        builder.Property(p => p.SalaryEstimatedAt).AsSortableTimestamp();
        builder.Ignore(p => p.SalaryEstimate);
        builder.HasIndex(p => p.Status);
        builder.Property(p => p.ArchivedAt).AsSortableTimestamp();
        builder.HasOne<Company>().WithMany().HasForeignKey(p => p.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(p => p.Sightings).WithOne().HasForeignKey(s => s.JobPostingId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(p => p.Sightings).AutoInclude();
        builder.HasArchivedFilter();
    }
}

internal sealed class SightingConfiguration : IEntityTypeConfiguration<Sighting>
{
    public void Configure(EntityTypeBuilder<Sighting> builder)
    {
        builder.ToTable("Sightings");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Source).IsRequired();
        builder.Property(s => s.SeenAt).AsSortableTimestamp();
        builder.HasIndex(s => new { s.Source, s.ExternalId }).IsUnique().HasFilter("ExternalId IS NOT NULL");
    }
}
