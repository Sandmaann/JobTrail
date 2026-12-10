using JobTrail.Application.Ai;

namespace JobTrail.Infrastructure.Ai;

/// <summary>Used with <c>Ai:Provider = None</c>: AI features are off.</summary>
internal sealed class DisabledAiProvider : IAiProvider
{
    public string Name => AiOptions.NoProvider;

    public string Model => string.Empty;

    public bool IsConfigured => false;

    public Task<AiProviderResponse> GenerateJsonAsync(AiProviderRequest request, CancellationToken cancellationToken) =>
        throw new AiException(AiErrorCodes.Unavailable, "AI is turned off.");
}
