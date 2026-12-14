using System.Text.Json;
using JobTrail.Application.Persistence;
using JobTrail.Domain.Ai;
using Microsoft.Extensions.Logging;

namespace JobTrail.Application.Ai;

/// <summary>Calls the configured provider and writes every call to the AI log, the same way for every provider.</summary>
internal sealed partial class AiClient(
    IAiProvider provider,
    IJobTrailDbContext db,
    TimeProvider timeProvider,
    ILogger<AiClient> logger) : IAiClient
{
    public AiStatus GetStatus() =>
        provider.IsConfigured ? new AiStatus(true, provider.Name, provider.Model) : new AiStatus(false, null, null);

    public async Task<AiResult> GenerateJsonAsync(AiRequest request, CancellationToken cancellationToken)
    {
        if (!provider.IsConfigured)
        {
            throw new AiException(AiErrorCodes.Unavailable, "AI is not configured.");
        }

        var log = new AiCallLog(
            new AiCallData(request.Purpose, request.RelatedEntity?.Type, request.RelatedEntity?.Id, provider.Name, provider.Model, request.Instructions, request.Input),
            timeProvider.GetUtcNow());
        var started = timeProvider.GetTimestamp();
        int Elapsed() => (int)timeProvider.GetElapsedTime(started).TotalMilliseconds;

        AiProviderResponse response;
        try
        {
            response = await provider.GenerateJsonAsync(
                new AiProviderRequest(request.Instructions, request.Input, request.Schema, request.MaxOutputTokens, request.WebSearch), cancellationToken);
        }
        catch (AiException e)
        {
            var answer = e.Response;
            await SaveFailureAsync(
                log,
                new AiCallOutcome(Elapsed(), answer?.Text, answer?.Model, answer?.InputTokens, answer?.OutputTokens, answer?.EstimatedCostUsd, e.Code, e.Message),
                request.Purpose);
            throw;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await SaveFailureAsync(log, new AiCallOutcome(Elapsed(), ErrorCode: AiErrorCodes.Cancelled, ErrorMessage: "Cancelled by the caller."), request.Purpose);
            throw;
        }
        catch (Exception e)
        {
            await SaveFailureAsync(log, new AiCallOutcome(Elapsed(), ErrorCode: AiErrorCodes.ProviderError, ErrorMessage: e.GetType().Name), request.Purpose);
            throw new AiException(AiErrorCodes.ProviderError, "The AI provider failed.", e);
        }

        var outcome = new AiCallOutcome(
            Elapsed(), response.Text, response.Model, response.InputTokens, response.OutputTokens, response.EstimatedCostUsd);
        JsonElement json;
        try
        {
            using var document = JsonDocument.Parse(response.Text);
            json = document.RootElement.Clone();
        }
        catch (JsonException)
        {
            await SaveFailureAsync(log, outcome with { ErrorCode = AiErrorCodes.InvalidResponse, ErrorMessage = "The answer is not valid JSON." }, request.Purpose);
            throw new AiException(AiErrorCodes.InvalidResponse, "The AI answer is not valid JSON.");
        }

        log.Complete(outcome);
        db.AiCallLogs.Add(log);
        await db.SaveChangesAsync(CancellationToken.None);
        LogSucceeded(provider.Name, log.Model, request.Purpose, outcome.DurationMs, outcome.InputTokens, outcome.OutputTokens);
        return new AiResult(json, log.Id);
    }

    // The log entry is written even if the caller has gone away, so the call stays traceable.
    private async Task SaveFailureAsync(AiCallLog log, AiCallOutcome outcome, string purpose)
    {
        log.Complete(outcome);
        db.AiCallLogs.Add(log);
        await db.SaveChangesAsync(CancellationToken.None);
        LogFailed(provider.Name, log.Model, purpose, outcome.ErrorCode!, outcome.DurationMs);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "AI call for {Purpose} via {Provider} ({Model}) took {DurationMs} ms, {InputTokens} input and {OutputTokens} output tokens")]
    private partial void LogSucceeded(string provider, string model, string purpose, int durationMs, int? inputTokens, int? outputTokens);

    [LoggerMessage(Level = LogLevel.Warning, Message = "AI call for {Purpose} via {Provider} ({Model}) failed with {ErrorCode} after {DurationMs} ms")]
    private partial void LogFailed(string provider, string model, string purpose, string errorCode, int durationMs);
}
