using JobTrail.Application.Ai;
using JobTrail.Infrastructure.Ai.Claude;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace JobTrail.Infrastructure.Ai;

internal static class AiServiceCollectionExtensions
{
    /// <summary>
    /// Provider names and their registrations. A new provider adds one entry here plus its implementation;
    /// nothing outside Infrastructure changes.
    /// </summary>
    private static readonly Dictionary<string, Action<IServiceCollection, IConfiguration>> Providers =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [AiOptions.NoProvider] = (services, _) => services.AddScoped<IAiProvider, DisabledAiProvider>(),
            [ClaudeAiProvider.ProviderName] = ClaudeAiProvider.Register,
        };

    public static IServiceCollection AddAi(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<AiOptions>()
            .Bind(configuration.GetSection(AiOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(o => Providers.ContainsKey(o.Provider), $"Ai:Provider must be one of: {string.Join(", ", Providers.Keys)}.")
            .ValidateOnStart();

        // An unknown provider fails the options validation on startup; register nothing for it here.
        var provider = configuration.GetSection(AiOptions.SectionName)[nameof(AiOptions.Provider)] ?? new AiOptions().Provider;
        if (Providers.TryGetValue(provider, out var register))
        {
            register(services, configuration);
        }

        return services;
    }

    /// <summary>Validated provider-neutral settings, for providers that need the timeout.</summary>
    internal static AiOptions GetAiOptions(this IServiceProvider services) => services.GetRequiredService<IOptions<AiOptions>>().Value;
}
