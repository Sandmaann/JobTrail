using JobTrail.Application.ServerLogs;
using JobTrail.Domain.ServerLogs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace JobTrail.Infrastructure.Logging;

public static class ServerLogServiceCollectionExtensions
{
    /// <summary>
    /// Keeps the warnings and errors of this process in the server log, in addition to the console. Call once per host
    /// with the host's source.
    /// </summary>
    public static IServiceCollection AddServerLog(this IServiceCollection services, IConfiguration configuration, ServerLogSource source)
    {
        services.AddOptions<ServerLogOptions>()
            .Bind(configuration.GetSection(ServerLogOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<ServerLogQueue>();
        services.AddSingleton<ILoggerProvider>(sp =>
            new DatabaseLoggerProvider(sp.GetRequiredService<ServerLogQueue>(), sp.GetRequiredService<TimeProvider>(), source));
        services.AddHostedService<ServerLogWriter>();
        return services;
    }
}
