using JobTrail.Domain.Mail;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JobTrail.Infrastructure.Persistence.Configurations;

internal sealed class MailRunConfiguration : IEntityTypeConfiguration<MailRun>
{
    public void Configure(EntityTypeBuilder<MailRun> builder)
    {
        builder.ToTable("MailRuns");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.StartedAt).AsSortableTimestamp();
        builder.Property(r => r.FinishedAt).AsSortableTimestamp();
        builder.Property(r => r.Error).HasMaxLength(MailRun.ErrorMaxLength);
        builder.Property(r => r.MailboxAddress).HasMaxLength(MailRun.AddressMaxLength);
        builder.HasIndex(r => r.StartedAt);
    }
}

internal sealed class ProcessedMailConfiguration : IEntityTypeConfiguration<ProcessedMail>
{
    public void Configure(EntityTypeBuilder<ProcessedMail> builder)
    {
        builder.ToTable("ProcessedMails");
        builder.HasKey(m => m.Key);
        builder.Property(m => m.Key).HasMaxLength(ProcessedMail.KeyMaxLength);
        builder.Property(m => m.Outcome).HasConversion<string>().HasMaxLength(20);
        builder.Property(m => m.ProcessedAt).AsSortableTimestamp();
        builder.HasIndex(m => m.ProcessedAt);
    }
}

internal sealed class MailSettingsConfiguration : IEntityTypeConfiguration<MailSettings>
{
    public void Configure(EntityTypeBuilder<MailSettings> builder)
    {
        builder.ToTable("MailSettings");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.PrimitiveCollection(s => s.AllowedSenders).IsRequired();
        builder.PrimitiveCollection(s => s.AliasDomains).IsRequired();
        builder.Property(s => s.ReprocessRequestedAt).AsSortableTimestamp();
    }
}
