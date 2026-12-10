using JobTrail.Application.Ai;

namespace JobTrail.Api.Tests.Ai;

/// <summary>An AI provider that answers from a delegate; no network.</summary>
internal sealed class FakeAiProvider(Func<AiProviderRequest, CancellationToken, Task<AiProviderResponse>>? answer = null) : IAiProvider
{
    public string Name => "Fake";

    public string Model => "fake-model";

    public bool IsConfigured { get; init; } = true;

    public List<AiProviderRequest> Requests { get; } = [];

    public Task<AiProviderResponse> GenerateJsonAsync(AiProviderRequest request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        return answer?.Invoke(request, cancellationToken)
            ?? Task.FromResult(new AiProviderResponse("""{"title":"Software Developer"}""", "fake-model-2", 120, 30, 0.0012m));
    }
}
