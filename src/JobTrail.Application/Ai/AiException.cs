namespace JobTrail.Application.Ai;

/// <summary>An AI call could not be made or failed. <see cref="Code"/> is one of <see cref="AiErrorCodes"/>.</summary>
public sealed class AiException(string code, string message, Exception? innerException = null, AiProviderResponse? response = null)
    : Exception(message, innerException)
{
    public string Code { get; } = code;

    /// <summary>What the provider answered, if it answered at all (e.g. a refusal); kept for the AI log.</summary>
    public AiProviderResponse? Response { get; } = response;
}

/// <summary>Stable, provider-neutral error codes for AI calls; the Api returns them as problem codes.</summary>
public static class AiErrorCodes
{
    /// <summary>No provider is configured (e.g. no API key).</summary>
    public const string Unavailable = "ai_unavailable";

    /// <summary>The provider rejected the credentials.</summary>
    public const string AuthFailed = "ai_auth_failed";

    /// <summary>The provider's rate limit was hit; try again later.</summary>
    public const string RateLimited = "ai_rate_limited";

    /// <summary>The provider did not answer in time.</summary>
    public const string Timeout = "ai_timeout";

    /// <summary>The provider failed or could not be reached.</summary>
    public const string ProviderError = "ai_provider_error";

    /// <summary>The model declined the request.</summary>
    public const string Refused = "ai_refused";

    /// <summary>The answer was cut off or was not valid JSON.</summary>
    public const string InvalidResponse = "ai_invalid_response";

    /// <summary>The caller cancelled the request (only in the AI log).</summary>
    public const string Cancelled = "ai_cancelled";
}
