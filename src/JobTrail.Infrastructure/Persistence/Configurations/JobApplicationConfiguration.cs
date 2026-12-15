using JobTrail.Domain.Applications;
using JobTrail.Domain.Companies;
using JobTrail.Domain.Postings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JobTrail.Infrastructure.Persistence.Configurations;

internal sealed class JobApplicationConfiguration : IEntityTypeConfiguration<JobApplication>
{
    public void Configure(EntityTypeBuilder<JobApplication> builder)
    {
        builder.ToTable("Applications");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.Status).HasConversion<string>();
        builder.Property(a => a.CreatedAt).AsSortableTimestamp();
        builder.Property(a => a.CoverLetterUpdatedAt).AsSortableTimestamp();
        builder.Property(a => a.ArchivedAt).AsSortableTimestamp();
        builder.HasIndex(a => a.Status);
        builder.HasIndex(a => a.NextStepDue);

        // A company or posting that still has applications is archived, not deleted.
        builder.HasOne<Company>().WithMany().HasForeignKey(a => a.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<JobPosting>().WithMany().HasForeignKey(a => a.JobPostingId).OnDelete(DeleteBehavior.Restrict);

        // Deleting a wrong contact clears the references.
        builder.HasOne<Contact>().WithMany().HasForeignKey(a => a.RecruiterContactId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<Contact>().WithMany().HasForeignKey(a => a.ContactPersonId).OnDelete(DeleteBehavior.SetNull);

        builder.HasMany(a => a.History).WithOne().HasForeignKey(e => e.ApplicationId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(a => a.History).AutoInclude();
        builder.HasArchivedFilter();
    }
}

internal sealed class HistoryEntryConfiguration : IEntityTypeConfiguration<HistoryEntry>
{
    public void Configure(EntityTypeBuilder<HistoryEntry> builder)
    {
        builder.ToTable("HistoryEntries");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Type).HasConversion<string>();
        builder.Property(e => e.Direction).HasConversion<string>();
        builder.HasOne<Contact>().WithMany().HasForeignKey(e => e.ContactId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<HistoryEntry>().WithMany().HasForeignKey(e => e.InReplyToId).OnDelete(DeleteBehavior.SetNull);
        builder.HasIndex(e => e.OccurredOn);
    }
}
