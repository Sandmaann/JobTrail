using JobTrail.Api.Tests.Infrastructure;
using JobTrail.Application.Activity;
using JobTrail.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace JobTrail.Api.Tests.Ai;

/// <summary>A migrated database on a temporary data directory.</summary>
internal sealed class AiTestDatabase : IDisposable
{
    private readonly TempDataDirectory _data = new();

    public static async Task<AiTestDatabase> CreateAsync(CancellationToken cancellationToken)
    {
        var database = new AiTestDatabase();
        await using var context = database.CreateContext();
        await context.Database.MigrateAsync(cancellationToken);
        return database;
    }

    public JobTrailDbContext CreateContext(IActivityRecorder? activityRecorder = null) =>
        new(new DbContextOptionsBuilder<JobTrailDbContext>().UseSqlite($"Data Source={_data.DatabaseFile}").Options, activityRecorder);

    public void Dispose() => _data.Dispose();
}
