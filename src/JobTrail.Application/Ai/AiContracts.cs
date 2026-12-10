using System.Text.Json;

namespace JobTrail.Application.Ai;

/// <summary>A request for a structured (JSON) answer.</summary>
/// <param name="Purpose">What the call is for, e.g. "capture"; shown in the AI log.</param>
/// <param name="Instructions">The instructions (system prompt) for the model.</param>
/// <param name="Input">The text to work on.</param>
/// <param name="Schema">JSON schema (an object) the answer must match.</param>
/// <param name="RelatedEntity">The record the call belongs to, if any.</param>
/// <param name="MaxOutputTokens">Upper limit for the answer, including any reasoning of the model.</param>
public sealed record AiRequest(
    string Purpose,
    string Instructions,
    string Input,
    JsonElement Schema,
    AiRelatedEntity? RelatedEntity = null,
    int MaxOutputTokens = AiRequest.DefaultMaxOutputTokens)
{
    public const int DefaultMaxOutputTokens = 16000;
}

/// <summary>A record an AI call belongs to, e.g. ("JobPosting", id).</summary>
public sealed record AiRelatedEntity(string Type, Guid Id);

/// <summary>The parsed JSON answer and the id of its AI log entry.</summary>
public sealed record AiResult(JsonElement Json, Guid LogId);

/// <summary>Whether AI features can be used, and with which provider and model.</summary>
public sealed record AiStatus(bool Available, string? Provider, string? Model);

/// <summary>The request a provider receives; provider-neutral.</summary>
public sealed record AiProviderRequest(string Instructions, string Input, JsonElement Schema, int MaxOutputTokens);

/// <summary>A provider's answer: the raw text and what the call used.</summary>
public sealed record AiProviderResponse(
    string Text,
    string Model,
    int? InputTokens,
    int? OutputTokens,
    decimal? EstimatedCostUsd);
