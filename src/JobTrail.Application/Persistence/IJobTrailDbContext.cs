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
using Microsoft.EntityFrameworkCore;

namespace JobTrail.Application.Persistence;

/// <summary>
/// Data access for application services. Implemented by the EF Core context in Infrastructure; services query with LINQ.
/// Archived records are filtered out unless <see cref="ArchivedFilter.IncludeArchived{T}(IQueryable{T})"/> is used.
/// </summary>
public interface IJobTrailDbContext
{
    DbSet<Company> Companies { get; }

    DbSet<Contact> Contacts { get; }

    DbSet<JobPosting> JobPostings { get; }

    DbSet<JobApplication> Applications { get; }

    DbSet<AiCallLog> AiCallLogs { get; }

    DbSet<ActivityEntry> ActivityEntries { get; }

    DbSet<ApiToken> ApiTokens { get; }

    DbSet<SearchProfile> SearchProfiles { get; }

    DbSet<CoverLetterProfile> CoverLetterProfiles { get; }

    DbSet<CoverLetterLayout> CoverLetterLayouts { get; }

    DbSet<CoverLetterLayoutFile> CoverLetterLayoutFiles { get; }

    DbSet<FetchRun> FetchRuns { get; }

    DbSet<AiBudgetDay> AiBudgetDays { get; }

    DbSet<MailRun> MailRuns { get; }

    DbSet<ProcessedMail> ProcessedMails { get; }

    DbSet<MailSettings> MailSettings { get; }

    DbSet<ServerLogEntry> ServerLogEntries { get; }

    DbSet<MasterDocument> MasterDocuments { get; }

    DbSet<MasterDocumentVersion> MasterDocumentVersions { get; }

    DbSet<DocumentPackage> DocumentPackages { get; }

    DbSet<PackageFile> PackageFiles { get; }

    DbSet<DocumentSettings> DocumentSettings { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
