using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace JobTrail.Infrastructure.Persistence;

/// <summary>
/// The application database. Includes the ASP.NET Core Identity user tables (single user, no roles).
/// </summary>
public sealed class JobTrailDbContext(DbContextOptions<JobTrailDbContext> options) : IdentityUserContext<IdentityUser>(options)
{
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(JobTrailDbContext).Assembly);
    }
}
