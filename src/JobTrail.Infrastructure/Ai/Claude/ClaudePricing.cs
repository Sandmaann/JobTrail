namespace JobTrail.Infrastructure.Ai.Claude;

/// <summary>
/// Anthropic list prices in US dollars per million tokens, for the cost estimate in the AI log.
/// Unknown models get no estimate. Update when prices change.
/// </summary>
internal static class ClaudePricing
{
    private sealed record Price(decimal Input, decimal Output, int? TierTokens = null, decimal TierInput = 0, decimal TierOutput = 0);

    private static readonly Dictionary<string, Price> Prices = new(StringComparer.OrdinalIgnoreCase)
    {
        // Haiku 5.5 costs more for prompts above 100K tokens.
        ["claude-haiku-5-5"] = new(0.10m, 0.50m, 100_000, 0.50m, 2.50m),
        ["claude-sonnet-5-5"] = new(2m, 10m),
        ["claude-opus-5-5"] = new(4m, 20m),
    };

    /// <summary>Price of one web search; reading pages costs only tokens.</summary>
    public const decimal WebSearch = 0.01m;

    public static decimal? Estimate(string model, int? inputTokens, int? outputTokens, int webSearches = 0)
    {
        if (!Prices.TryGetValue(model, out var price) || inputTokens is not { } input || outputTokens is not { } output)
        {
            return null;
        }

        var (inputPrice, outputPrice) = price.TierTokens is { } tier && input > tier
            ? (price.TierInput, price.TierOutput)
            : (price.Input, price.Output);
        return (((input * inputPrice) + (output * outputPrice)) / 1_000_000m) + (webSearches * WebSearch);
    }
}
