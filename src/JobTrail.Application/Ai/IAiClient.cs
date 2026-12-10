namespace JobTrail.Application.Ai;

/// <summary>Entry point for AI features. Every call goes through here and is written to the AI log.</summary>
public interface IAiClient
{
    AiStatus GetStatus();

    /// <summary>Asks the configured provider for a JSON answer matching the request's schema.</summary>
    /// <exception cref="AiException">AI is off, or the provider call failed.</exception>
    Task<AiResult> GenerateJsonAsync(AiRequest request, CancellationToken cancellationToken);
}
