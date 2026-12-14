using JobTrail.Application.Sources;
using JobTrail.Infrastructure.Sources.Bundesagentur;
using Microsoft.Extensions.DependencyInjection;

namespace JobTrail.Infrastructure.Sources;

internal static class SourcesServiceCollectionExtensions
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    public static IServiceCollection AddJobSources(this IServiceCollection services, Microsoft.Extensions.Configuration.IConfiguration configuration)
    {
        services.AddOptions<BundesagenturOptions>()
            .Bind(configuration.GetSection(BundesagenturOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddHttpClient<IJobSourceProvider, BundesagenturProvider>(BundesagenturProvider.HttpClientName, client =>
        {
            client.Timeout = Timeout;
            // A plain client name; no details about the user or the installation.
            client.DefaultRequestHeaders.UserAgent.ParseAdd("JobTrail");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        });
        return services;
    }
}
