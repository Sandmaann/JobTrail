using JobTrail.Application.Persistence;
using JobTrail.Domain.Ai;
using JobTrail.Domain.Applications;
using JobTrail.Domain.Companies;
using JobTrail.Domain.Postings;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace JobTrail.Infrastructure.Persistence;

/// <summary>
/// The application database. Includes the ASP.NET Core Identity user tables (single user, no roles).
/// </summary>
public sealed class JobTrailDbContext(DbContextOptions<JobTrailDbContext> options) : IdentityUserContext<IdentityUser>(options), IJobTrailDbContext
{
    public DbSet<Company> Companies => Set<Company>();

    public DbSet<Contact> Contacts => Set<Contact>();

    public DbSet<JobPosting> JobPostings => Set<JobPosting>();

    public DbSet<JobApplication> Applications => Set<JobApplication>();

    public DbSet<AiCallLog> AiCallLogs => Set<AiCallLog>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(JobTrailDbContext).Assembly);
    }
}
