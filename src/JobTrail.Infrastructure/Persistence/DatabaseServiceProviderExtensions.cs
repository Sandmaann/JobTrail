using Microsoft.Extensions.DependencyInjection;

namespace JobTrail.Infrastructure.Persistence;

public static class DatabaseServiceProviderExtensions
{
    /// <summary>Applies pending migrations. Called by the Api on startup.</summary>
    public static async Task MigrateDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var migrator = scope.ServiceProvider.GetRequiredService<IDatabaseMigrator>();
        await migrator.MigrateAsync(cancellationToken);
    }
}
