using Microsoft.EntityFrameworkCore;

namespace JobTrail.Infrastructure.Persistence;

public sealed class JobTrailDbContext(DbContextOptions<JobTrailDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(JobTrailDbContext).Assembly);
    }
}
