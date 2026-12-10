using System.Text.Json;
using JobTrail.Application.Ai;
using JobTrail.Domain.Ai;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace JobTrail.Api.Tests.Ai;

public sealed class AiClientTests : IAsyncLifetime
{
    private static readonly JsonElement Schema = JsonDocument.Parse("""{"type":"object","properties":{"title":{"type":"string"}}}""").RootElement;

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero));
    private AiTestDatabase _database = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => _database = await AiTestDatabase.CreateAsync(Ct);

    public ValueTask DisposeAsync()
    {
        _database.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Successful_call_returns_the_json_and_logs_everything()
    {
        var related = new AiRelatedEntity("JobPosting", Guid.CreateVersion7());
        var provider = new FakeAiProvider(async (_, _) =>
        {
            _time.Advance(TimeSpan.FromMilliseconds(1500));
            return await Task.FromResult(new AiProviderResponse("""{"title":"Software Developer"}""", "fake-model-2", 120, 30, 0.0012m));
        });

        var result = await GenerateAsync(provider, new AiRequest("capture", "Extract the posting.", "Some posting text", Schema, related, 2000));

        Assert.Equal("Software Developer", result.Json.GetProperty("title").GetString());
        var request = Assert.Single(provider.Requests);
        Assert.Equal(("Extract the posting.", "Some posting text", 2000), (request.Instructions, request.Input, request.MaxOutputTokens));
        var log = await SingleLogAsync();
        Assert.Equal(result.LogId, log.Id);
        Assert.True(log.Succeeded);
        Assert.Null(log.ErrorCode);
        Assert.Equal(_time.GetUtcNow().AddMilliseconds(-1500), log.CreatedAt);
        Assert.Equal(("capture", "JobPosting", related.Id), (log.Purpose, log.RelatedEntityType, log.RelatedEntityId));
        Assert.Equal(("Fake", "fake-model-2"), (log.Provider, log.Model));
        Assert.Equal(("Extract the posting.", "Some posting text"), (log.Instructions, log.Input));
        Assert.Equal("""{"title":"Software Developer"}""", log.Response);
        Assert.Equal((1500, 120, 30, 0.0012m), (log.DurationMs, log.InputTokens, log.OutputTokens, log.EstimatedCostUsd));
    }

    [Fact]
    public async Task Provider_error_is_rethrown_and_logged_with_the_answer()
    {
        var provider = new FakeAiProvider((_, _) => throw new AiException(
            AiErrorCodes.Refused, "Declined.", response: new AiProviderResponse("I can't help with that.", "fake-model", 50, 10, null)));

        var error = await Assert.ThrowsAsync<AiException>(() => GenerateAsync(provider));

        Assert.Equal(AiErrorCodes.Refused, error.Code);
        var log = await SingleLogAsync();
        Assert.False(log.Succeeded);
        Assert.Equal((AiErrorCodes.Refused, "Declined."), (log.ErrorCode, log.ErrorMessage));
        Assert.Equal(("I can't help with that.", 50, 10), (log.Response, log.InputTokens, log.OutputTokens));
    }

    [Fact]
    public async Task Answer_that_is_not_json_is_an_invalid_response()
    {
        var provider = new FakeAiProvider((_, _) => Task.FromResult(new AiProviderResponse("not json", "fake-model", 10, 5, null)));

        var error = await Assert.ThrowsAsync<AiException>(() => GenerateAsync(provider));

        Assert.Equal(AiErrorCodes.InvalidResponse, error.Code);
        var log = await SingleLogAsync();
        Assert.Equal((AiErrorCodes.InvalidResponse, "not json"), (log.ErrorCode, log.Response));
    }

    [Fact]
    public async Task Unexpected_exception_becomes_a_provider_error()
    {
        var provider = new FakeAiProvider((_, _) => throw new InvalidOperationException("boom"));

        var error = await Assert.ThrowsAsync<AiException>(() => GenerateAsync(provider));

        Assert.Equal(AiErrorCodes.ProviderError, error.Code);
        Assert.IsType<InvalidOperationException>(error.InnerException);
        Assert.Equal(AiErrorCodes.ProviderError, (await SingleLogAsync()).ErrorCode);
    }

    [Fact]
    public async Task Cancelled_call_is_logged_as_cancelled()
    {
        using var cancellation = new CancellationTokenSource();
        var provider = new FakeAiProvider(async (_, token) =>
        {
            await cancellation.CancelAsync();
            token.ThrowIfCancellationRequested();
            return null!;
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => GenerateAsync(provider, cancellationToken: cancellation.Token));

        Assert.Equal(AiErrorCodes.Cancelled, (await SingleLogAsync()).ErrorCode);
    }

    [Fact]
    public async Task Without_configuration_ai_is_unavailable_and_nothing_is_logged()
    {
        var provider = new FakeAiProvider { IsConfigured = false };

        var error = await Assert.ThrowsAsync<AiException>(() => GenerateAsync(provider));

        Assert.Equal(AiErrorCodes.Unavailable, error.Code);
        Assert.Empty(provider.Requests);
        await using var context = _database.CreateContext();
        Assert.False(await context.AiCallLogs.AnyAsync(Ct));
    }

    [Fact]
    public void Status_reflects_the_provider()
    {
        using var context = _database.CreateContext();

        Assert.Equal(new AiStatus(true, "Fake", "fake-model"), CreateClient(new FakeAiProvider(), context).GetStatus());
        Assert.Equal(new AiStatus(false, null, null), CreateClient(new FakeAiProvider { IsConfigured = false }, context).GetStatus());
    }

    private async Task<AiResult> GenerateAsync(IAiProvider provider, AiRequest? request = null, CancellationToken? cancellationToken = null)
    {
        await using var context = _database.CreateContext();
        return await CreateClient(provider, context)
            .GenerateJsonAsync(request ?? new AiRequest("capture", "Instructions", "Input", Schema), cancellationToken ?? Ct);
    }

    private AiClient CreateClient(IAiProvider provider, JobTrail.Infrastructure.Persistence.JobTrailDbContext context) =>
        new(provider, context, _time, NullLogger<AiClient>.Instance);

    private async Task<AiCallLog> SingleLogAsync()
    {
        await using var context = _database.CreateContext();
        return await context.AiCallLogs.SingleAsync(Ct);
    }
}
