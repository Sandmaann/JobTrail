namespace JobTrail.Application.Ai;

/// <summary>
/// One AI provider (e.g. Claude). Implementations live in Infrastructure and are the only place that knows
/// provider types; adding a provider means adding an implementation. Failures are reported as
/// <see cref="AiException"/> with a code from <see cref="AiErrorCodes"/>.
/// </summary>
public interface IAiProvider
{
    /// <summary>Provider name, e.g. "Claude".</summary>
    string Name { get; }

    /// <summary>The configured model.</summary>
    string Model { get; }

    /// <summary>False when the provider lacks configuration (e.g. no API key); AI features are then off.</summary>
    bool IsConfigured { get; }

    Task<AiProviderResponse> GenerateJsonAsync(AiProviderRequest request, CancellationToken cancellationToken);
}
