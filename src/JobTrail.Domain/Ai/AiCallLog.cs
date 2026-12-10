using JobTrail.Domain.Common;

namespace JobTrail.Domain.Ai;

/// <summary>
/// One call to an AI provider, kept in full so the user can trace what was sent and what came back.
/// Never contains credentials. Old entries are deleted after the configured retention period.
/// </summary>
public sealed class AiCallLog : Entity
{
    public AiCallLog(AiCallData call, DateTimeOffset createdAt)
    {
        CreatedAt = createdAt;
        Purpose = Guard.Required(call.Purpose, "Purpose");
        RelatedEntityType = Guard.Optional(call.RelatedEntityType);
        RelatedEntityId = RelatedEntityType is null ? null : call.RelatedEntityId;
        Provider = Guard.Required(call.Provider, "Provider");
        Model = Guard.Required(call.Model, "Model");
        Instructions = call.Instructions ?? string.Empty;
        Input = call.Input ?? string.Empty;
    }

    private AiCallLog()
    {
    }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>What the call was for, e.g. "capture".</summary>
    public string Purpose { get; private set; } = string.Empty;

    /// <summary>Type of the record the call belongs to, e.g. "JobPosting"; null if none.</summary>
    public string? RelatedEntityType { get; private set; }

    public Guid? RelatedEntityId { get; private set; }

    public string Provider { get; private set; } = string.Empty;

    public string Model { get; private set; } = string.Empty;

    /// <summary>The instructions (system prompt) sent to the model.</summary>
    public string Instructions { get; private set; } = string.Empty;

    /// <summary>The input text sent to the model.</summary>
    public string Input { get; private set; } = string.Empty;

    /// <summary>The raw response text, if the provider returned one.</summary>
    public string? Response { get; private set; }

    public int DurationMs { get; private set; }

    public int? InputTokens { get; private set; }

    public int? OutputTokens { get; private set; }

    /// <summary>Estimated cost in US dollars from the provider's list prices; null if the model's prices are unknown.</summary>
    public decimal? EstimatedCostUsd { get; private set; }

    public bool Succeeded { get; private set; }

    /// <summary>Stable error code if the call failed.</summary>
    public string? ErrorCode { get; private set; }

    public string? ErrorMessage { get; private set; }

    /// <summary>Links the entry to the record it led to, e.g. the posting saved from a capture preview.</summary>
    public void RelateTo(string entityType, Guid entityId)
    {
        RelatedEntityType = Guard.Required(entityType, "RelatedEntityType");
        RelatedEntityId = entityId;
    }

    /// <summary>Records the provider's answer. A response can be present on failure too, e.g. when it was not valid JSON.</summary>
    public void Complete(AiCallOutcome outcome)
    {
        Model = Guard.Optional(outcome.Model) ?? Model;
        Response = outcome.Response;
        DurationMs = Math.Max(0, outcome.DurationMs);
        InputTokens = outcome.InputTokens;
        OutputTokens = outcome.OutputTokens;
        EstimatedCostUsd = outcome.EstimatedCostUsd;
        Succeeded = outcome.ErrorCode is null;
        ErrorCode = outcome.ErrorCode;
        ErrorMessage = Guard.Optional(outcome.ErrorMessage);
    }
}

/// <summary>What is sent to the provider.</summary>
public sealed record AiCallData(
    string Purpose,
    string? RelatedEntityType,
    Guid? RelatedEntityId,
    string Provider,
    string Model,
    string? Instructions,
    string? Input);

/// <summary>What came back. <paramref name="ErrorCode"/> is null for a successful call.</summary>
public sealed record AiCallOutcome(
    int DurationMs,
    string? Response = null,
    string? Model = null,
    int? InputTokens = null,
    int? OutputTokens = null,
    decimal? EstimatedCostUsd = null,
    string? ErrorCode = null,
    string? ErrorMessage = null);
