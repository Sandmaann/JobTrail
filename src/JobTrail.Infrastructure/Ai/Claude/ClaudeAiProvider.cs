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
            Timeout = TimeSpan.FromSeconds(aiOptions.Value.TimeoutSeconds),
            MaxRetries = _options.MaxRetries,
        };

        Message message;
        try
        {
            message = await client.Messages.Create(BuildParams(request), cancellationToken);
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

        var model = message.Model.Raw();
        var inputTokens = (int)message.Usage.InputTokens;
        var outputTokens = (int)message.Usage.OutputTokens;
        var text = string.Concat(message.Content.Select(b => b.Value).OfType<TextBlock>().Select(t => t.Text));
        var response = new AiProviderResponse(text, model, inputTokens, outputTokens, ClaudePricing.Estimate(_options.Model, inputTokens, outputTokens));

        if (message.StopReason == StopReason.Refusal)
        {
            throw new AiException(AiErrorCodes.Refused, "Claude declined the request.", response: response);
        }

        if (message.StopReason == StopReason.MaxTokens)
        {
            throw new AiException(AiErrorCodes.InvalidResponse, "The answer was cut off at the token limit.", response: response);
        }

        return response;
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
        };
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
