using JobTrail.Application.Activity;
using JobTrail.Application.Persistence;
using JobTrail.Domain.Activity;
using JobTrail.Domain.Ai;
using JobTrail.Domain.Applications;
using JobTrail.Domain.Budgets;
using JobTrail.Domain.Companies;
using JobTrail.Domain.CoverLetters;
using JobTrail.Domain.Documents;
using JobTrail.Domain.Mail;
using JobTrail.Domain.Postings;
using JobTrail.Domain.Search;
using JobTrail.Domain.ServerLogs;
using JobTrail.Domain.Sources;
using JobTrail.Domain.Tokens;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace JobTrail.Infrastructure.Persistence;

/// <summary>
/// The application database. Includes the ASP.NET Core Identity user tables (single user, no roles).
/// With an <see cref="IActivityRecorder"/>, every save also records the activity of the changed records.
/// </summary>
public sealed class JobTrailDbContext(DbContextOptions<JobTrailDbContext> options, IActivityRecorder? activityRecorder = null)
    : IdentityUserContext<IdentityUser>(options), IJobTrailDbContext
{
    public DbSet<Company> Companies => Set<Company>();

    public DbSet<Contact> Contacts => Set<Contact>();

    public DbSet<JobPosting> JobPostings => Set<JobPosting>();

    public DbSet<JobApplication> Applications => Set<JobApplication>();

    public DbSet<AiCallLog> AiCallLogs => Set<AiCallLog>();

    public DbSet<ActivityEntry> ActivityEntries => Set<ActivityEntry>();

    public DbSet<ApiToken> ApiTokens => Set<ApiToken>();

    public DbSet<SearchProfile> SearchProfiles => Set<SearchProfile>();

    public DbSet<CoverLetterProfile> CoverLetterProfiles => Set<CoverLetterProfile>();

    public DbSet<CoverLetterLayout> CoverLetterLayouts => Set<CoverLetterLayout>();

    public DbSet<CoverLetterLayoutFile> CoverLetterLayoutFiles => Set<CoverLetterLayoutFile>();

    public DbSet<FetchRun> FetchRuns => Set<FetchRun>();

    public DbSet<AiBudgetDay> AiBudgetDays => Set<AiBudgetDay>();

    public DbSet<MailRun> MailRuns => Set<MailRun>();

    public DbSet<ProcessedMail> ProcessedMails => Set<ProcessedMail>();

    public DbSet<MailSettings> MailSettings => Set<MailSettings>();

    public DbSet<ServerLogEntry> ServerLogEntries => Set<ServerLogEntry>();

    public DbSet<MasterDocument> MasterDocuments => Set<MasterDocument>();

    public DbSet<DocumentPackage> DocumentPackages => Set<DocumentPackage>();

    public DbSet<PackageFile> PackageFiles => Set<PackageFile>();

    public DbSet<DocumentSettings> DocumentSettings => Set<DocumentSettings>();

    public DbSet<MasterDocumentVersion> MasterDocumentVersions => Set<MasterDocumentVersion>();

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        if (activityRecorder is not null)
        {
            await activityRecorder.RecordAsync(this, cancellationToken);
        }

        return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(JobTrailDbContext).Assembly);
    }
}
