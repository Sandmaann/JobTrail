using System.ComponentModel.DataAnnotations;

namespace JobTrail.Application.Ai;

/// <summary>Provider-neutral AI settings (section <c>Ai</c>). Provider-specific settings live in their own sub-section.</summary>
public sealed class AiOptions
{
    public const string SectionName = "Ai";

    public const string NoProvider = "None";

    /// <summary>Which provider to use, e.g. "Claude"; "None" turns AI off. Infrastructure validates the name.</summary>
    [Required(AllowEmptyStrings = false)]
    public string Provider { get; set; } = "Claude";

    /// <summary>Time limit for one provider call.</summary>
    [Range(5, 600)]
    public int TimeoutSeconds { get; set; } = 60;

    /// <summary>Time limit for one provider call with web search, which reads several pages.</summary>
    [Range(5, 600)]
    public int WebSearchTimeoutSeconds { get; set; } = 300;

    /// <summary>AI log entries older than this are deleted.</summary>
    [Range(1, 3650)]
    public int LogRetentionDays { get; set; } = 90;
}
