using JobTrail.Domain.Activity;
using JobTrail.Domain.Ai;
using JobTrail.Domain.Applications;
using JobTrail.Domain.Companies;
using JobTrail.Domain.Postings;
using JobTrail.Domain.Scoring;
using JobTrail.Domain.Search;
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

    DbSet<FetchRun> FetchRuns { get; }

    DbSet<ScoringDay> ScoringDays { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
