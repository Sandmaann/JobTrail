using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Messages;
using JobTrail.Application.Ai;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace JobTrail.Infrastructure.Ai.Claude;

/// <summary>Claude through the official Anthropic SDK; the only place that knows Anthropic types.</summary>
internal sealed class ClaudeAiProvider(HttpClient httpClient, IOptions<ClaudeOptions> options, IOptions<AiOptions> aiOptions) : IAiProvider
{
    public const string ProviderName = "Claude";

    public const string HttpClientName = "Claude";

    /// <summary>How often a paused web search turn is continued before the call fails.</summary>
    private const int MaxContinuations = 3;

    private readonly ClaudeOptions _options = options.Value;

    public string Name => ProviderName;

    public string Model => _options.Model;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_options.ApiKey);

    public static void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<ClaudeOptions>()
            .Bind(configuration.GetSection(ClaudeOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        // The SDK enforces the timeout per attempt; the HttpClient must not cut calls off earlier.
        services.AddHttpClient(HttpClientName, client => client.Timeout = Timeout.InfiniteTimeSpan);
        services.AddScoped<IAiProvider>(sp => new ClaudeAiProvider(
            sp.GetRequiredService<IHttpClientFactory>().CreateClient(HttpClientName),
            sp.GetRequiredService<IOptions<ClaudeOptions>>(),
            sp.GetRequiredService<IOptions<AiOptions>>()));
    }

    public async Task<AiProviderResponse> GenerateJsonAsync(AiProviderRequest request, CancellationToken cancellationToken)
    {
        if (!IsConfigured)
        {
            throw new AiException(AiErrorCodes.Unavailable, "No Anthropic API key is configured.");
        }

        var client = new AnthropicClient
        {
            ApiKey = _options.ApiKey,
            HttpClient = httpClient,
            Timeout = TimeSpan.FromSeconds(request.WebSearch is null ? aiOptions.Value.TimeoutSeconds : aiOptions.Value.WebSearchTimeoutSeconds),
            MaxRetries = _options.MaxRetries,
        };

        var parameters = BuildParams(request);
        var messages = new List<MessageParam>(parameters.Messages);
        MessageCreateParamsContainer? container = null;
        var (inputTokens, outputTokens, searches) = (0, 0, 0);
        Message message;
        for (var attempt = 0; ; attempt++)
        {
            message = await SendAsync(client, parameters with { Messages = messages, Container = container }, cancellationToken);
            inputTokens += (int)message.Usage.InputTokens;
            outputTokens += (int)message.Usage.OutputTokens;
            searches += (int)(message.Usage.ServerToolUse?.WebSearchRequests ?? 0);
            if (message.Container is { } live)
            {
                container = live.ID;
            }

            // A long search turn is paused by the API; sending it back unchanged continues it.
            if (message.StopReason != StopReason.PauseTurn || attempt >= MaxContinuations)
            {
                break;
            }

            messages.Add(new AssistantMessageParam { Content = message.Content.Select(b => new ContentBlockParam(b.Json)).ToList() });
        }

        var model = message.Model.Raw();
        var response = new AiProviderResponse(
            FinalText(message.Content), model, inputTokens, outputTokens, ClaudePricing.Estimate(_options.Model, inputTokens, outputTokens, searches));

        if (message.StopReason == StopReason.Refusal)
        {
            throw new AiException(AiErrorCodes.Refused, "Claude declined the request.", response: response);
        }

        if (message.StopReason == StopReason.MaxTokens)
        {
            throw new AiException(AiErrorCodes.InvalidResponse, "The answer was cut off at the token limit.", response: response);
        }

        if (message.StopReason == StopReason.PauseTurn)
        {
            throw new AiException(AiErrorCodes.InvalidResponse, "The web search did not finish.", response: response);
        }

        return response;
    }

    /// <summary>
    /// The answer: the text after the last tool block. With web search, the model may write a few words before it searches;
    /// only the text at the end is the JSON answer.
    /// </summary>
    internal static string FinalText(IReadOnlyList<ContentBlock> content)
    {
        var last = -1;
        for (var i = 0; i < content.Count; i++)
        {
            if (content[i].Value is not (TextBlock or ThinkingBlock or RedactedThinkingBlock))
            {
                last = i;
            }
        }

        return string.Concat(content.Skip(last + 1).Select(b => b.Value).OfType<TextBlock>().Select(t => t.Text));
    }

    private async Task<Message> SendAsync(AnthropicClient client, MessageCreateParams parameters, CancellationToken cancellationToken)
    {
        try
        {
            return await client.Messages.Create(parameters, cancellationToken);
        }
        catch (AnthropicUnauthorizedException e)
        {
            throw new AiException(AiErrorCodes.AuthFailed, "Anthropic rejected the API key.", e);
        }
        catch (AnthropicForbiddenException e)
        {
            throw new AiException(AiErrorCodes.AuthFailed, "The API key may not use this model.", e);
        }
        catch (AnthropicRateLimitException e)
        {
            throw new AiException(AiErrorCodes.RateLimited, "Anthropic's rate limit was hit.", e);
        }
        catch (AnthropicBadRequestException e)
        {
            throw new AiException(AiErrorCodes.ProviderError, $"Anthropic rejected the request: {e.Message}", e);
        }
        catch (AnthropicNotFoundException e)
        {
            throw new AiException(AiErrorCodes.ProviderError, $"Unknown model '{_options.Model}'.", e);
        }
        catch (AnthropicServiceException e)
        {
            throw new AiException(AiErrorCodes.ProviderError, $"Anthropic failed: {e.Message}", e);
        }
        catch (AnthropicIOException e)
        {
            throw new AiException(AiErrorCodes.ProviderError, "Anthropic could not be reached.", e);
        }
        catch (TaskCanceledException e) when (!cancellationToken.IsCancellationRequested)
        {
            throw new AiException(AiErrorCodes.Timeout, "Anthropic did not answer in time.", e);
        }
    }

    private MessageCreateParams BuildParams(AiProviderRequest request)
    {
        var schema = request.Schema.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.Clone());
        var outputConfig = new OutputConfig { Format = new JsonOutputFormat { Schema = schema } };
        if (!string.IsNullOrEmpty(_options.Effort))
        {
            outputConfig = outputConfig with { Effort = ParseEffort(_options.Effort) };
        }

        return new MessageCreateParams
        {
            Model = _options.Model,
            MaxTokens = request.MaxOutputTokens,
            System = request.Instructions,
            Messages = [new UserMessageParam { Content = request.Input }],
            OutputConfig = outputConfig,
            Tools = request.WebSearch is { } search ? WebTools(search) : null,
        };
    }

    /// <summary>Web search plus reading the pages found, both kept away from the blocked domains.</summary>
    internal static List<ToolUnion> WebTools(AiWebSearch search)
    {
        List<string>? blocked = search.BlockedDomains.Count == 0 ? null : [.. search.BlockedDomains];
        return
        [
            new ToolUnion(new WebSearchTool20260318 { MaxUses = search.MaxSearches, BlockedDomains = blocked }),
            new ToolUnion(new WebFetchTool20260318 { MaxUses = search.MaxSearches, BlockedDomains = blocked }),
        ];
    }

    private static Effort ParseEffort(string effort) => effort switch
    {
        "low" => Effort.Low,
        "medium" => Effort.Medium,
        "high" => Effort.High,
        "xhigh" => Effort.Xhigh,
        _ => Effort.Max,
    };
}
