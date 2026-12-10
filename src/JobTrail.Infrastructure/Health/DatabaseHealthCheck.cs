using JobTrail.Infrastructure.Persistence;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace JobTrail.Infrastructure.Health;

/// <summary>Healthy when the database is reachable and all migrations are applied.</summary>
public sealed class DatabaseHealthCheck(IDatabaseMigrator migrator) : IHealthCheck
{
    public const string Name = "database";

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            return await migrator.HasPendingMigrationsAsync(cancellationToken)
                ? HealthCheckResult.Unhealthy("Database migrations are pending.")
                : HealthCheckResult.Healthy();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return HealthCheckResult.Unhealthy("Database is not reachable.", ex);
        }
    }
}
