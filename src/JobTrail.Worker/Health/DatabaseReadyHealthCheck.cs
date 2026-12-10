using JobTrail.Worker.Database;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace JobTrail.Worker.Health;

/// <summary>Unhealthy until the Api has applied the migrations.</summary>
public sealed class DatabaseReadyHealthCheck(DatabaseReadiness readiness) : IHealthCheck
{
    public const string Name = "database";

    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
        Task.FromResult(readiness.IsReady
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("Waiting for database migrations."));
}
