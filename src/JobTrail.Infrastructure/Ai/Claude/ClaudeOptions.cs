using System.ComponentModel.DataAnnotations;

namespace JobTrail.Infrastructure.Ai.Claude;

/// <summary>Settings of the Claude provider (section <c>Ai:Claude</c>).</summary>
public sealed class ClaudeOptions
{
    public const string SectionName = "Ai:Claude";

    /// <summary>Anthropic API key. Set only through the environment (<c>Ai__Claude__ApiKey</c>); without it AI is off.</summary>
    public string? ApiKey { get; set; }

    /// <summary>Model id; a small, cheap model is enough for extraction.</summary>
    [Required(AllowEmptyStrings = false)]
    public string Model { get; set; } = "claude-haiku-5-5";

    /// <summary>Reasoning effort (low, medium, high, xhigh, max); empty sends none, for models without effort support.</summary>
    [AllowedValues("", "low", "medium", "high", "xhigh", "max", null)]
    public string? Effort { get; set; } = "low";

    /// <summary>Retries of the SDK for connection errors, timeouts, rate limits and overload.</summary>
    [Range(0, 5)]
    public int MaxRetries { get; set; } = 1;
}
