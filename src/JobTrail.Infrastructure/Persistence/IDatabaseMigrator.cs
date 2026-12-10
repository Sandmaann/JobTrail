namespace JobTrail.Infrastructure.Persistence;

/// <summary>Applies and inspects EF Core migrations. Only the Api migrates; the Worker waits.</summary>
public interface IDatabaseMigrator
{
    Task MigrateAsync(CancellationToken cancellationToken);

    Task<bool> HasPendingMigrationsAsync(CancellationToken cancellationToken);
}
