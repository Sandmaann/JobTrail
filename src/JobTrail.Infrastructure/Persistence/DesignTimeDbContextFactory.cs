using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace JobTrail.Infrastructure.Persistence;

/// <summary>Used by <c>dotnet ef</c> only; the database path does not matter for creating migrations.</summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<JobTrailDbContext>
{
    public JobTrailDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<JobTrailDbContext>()
            .UseSqlite(SqliteConnectionStrings.ForDataDirectory(Path.GetTempPath()))
            .Options;
        return new JobTrailDbContext(options);
    }
}
