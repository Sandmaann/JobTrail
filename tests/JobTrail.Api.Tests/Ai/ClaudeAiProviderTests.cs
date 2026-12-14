using System.Net;
using System.Text;
using System.Text.Json;
using JobTrail.Application.Ai;
using JobTrail.Infrastructure.Ai.Claude;
using Microsoft.Extensions.Options;

namespace JobTrail.Api.Tests.Ai;

/// <summary>The Claude provider against a fake HTTP endpoint; no real API calls.</summary>
public sealed class ClaudeAiProviderTests
{
    private static readonly JsonElement Schema = JsonDocument.Parse(
        """{"type":"object","properties":{"title":{"type":"string"}},"required":["title"],"additionalProperties":false}""").RootElement;

    private static readonly AiProviderRequest Request = new("Extract the posting.", "Posting text", Schema, 4000);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Sends_a_structured_output_request_and_reads_the_answer()
    {
        var handler = new FakeHandler(_ => Json(HttpStatusCode.OK, Message("""{\"title\":\"Software Developer\"}""", "end_turn", 2000, 400)));

        var response = await CreateProvider(handler).GenerateJsonAsync(Request, Ct);

        Assert.Equal("""{"title":"Software Developer"}""", response.Text);
        Assert.Equal(("claude-haiku-5-5", 2000, 400), (response.Model, response.InputTokens, response.OutputTokens));
        Assert.Equal(0.0004m, response.EstimatedCostUsd); // 2000 × $0.10 + 400 × $0.50 per million tokens

        var sent = Assert.Single(handler.Requests);
        Assert.Equal("test-key", sent.ApiKey);
        var body = sent.Body.RootElement;
        Assert.Equal("claude-haiku-5-5", body.GetProperty("model").GetString());
        Assert.Equal(4000, body.GetProperty("max_tokens").GetInt32());
        Assert.Equal("Extract the posting.", body.GetProperty("system").GetString());
        var message = Assert.Single(body.GetProperty("messages").EnumerateArray());
        Assert.Equal("user", message.GetProperty("role").GetString());
        Assert.Equal("Posting text", message.GetProperty("content").GetString());
        var outputConfig = body.GetProperty("output_config");
        Assert.Equal("low", outputConfig.GetProperty("effort").GetString());
        Assert.Equal("json_schema", outputConfig.GetProperty("format").GetProperty("type").GetString());
        Assert.Equal(Schema.GetRawText(), outputConfig.GetProperty("format").GetProperty("schema").GetRawText());
    }

    [Fact]
    public async Task Web_search_sends_search_and_fetch_tools_with_the_blocked_domains()
    {
        var handler = new FakeHandler(_ => Json(HttpStatusCode.OK, Message("{}", "end_turn", 1, 1)));

        await CreateProvider(handler).GenerateJsonAsync(
            Request with { WebSearch = new AiWebSearch(["portal.example", "jobs.example"], 4) }, Ct);

        var tools = Assert.Single(handler.Requests).Body.RootElement.GetProperty("tools").EnumerateArray().ToList();
        Assert.Equal(["web_search_20260318", "web_fetch_20260318"], tools.Select(t => t.GetProperty("type").GetString()));
        Assert.All(tools, tool =>
        {
            Assert.Equal(4, tool.GetProperty("max_uses").GetInt32());
            Assert.Equal(["portal.example", "jobs.example"], tool.GetProperty("blocked_domains").EnumerateArray().Select(d => d.GetString()));
        });
    }

    [Fact]
    public async Task Without_web_search_no_tools_are_sent()
    {
        var handler = new FakeHandler(_ => Json(HttpStatusCode.OK, Message("{}", "end_turn", 1, 1)));

        await CreateProvider(handler).GenerateJsonAsync(Request, Ct);

        Assert.False(Assert.Single(handler.Requests).Body.RootElement.TryGetProperty("tools", out _));
    }

    [Fact]
    public async Task Paused_search_turn_is_continued_and_searches_are_priced()
    {
        var responses = new Queue<string>([SearchMessage("pause_turn", "Ich suche."), SearchMessage("end_turn", "Gefunden.", """{\"title\":\"Developer\"}""")]);
        var handler = new FakeHandler(_ => Json(HttpStatusCode.OK, responses.Dequeue()));

        var response = await CreateProvider(handler).GenerateJsonAsync(Request with { WebSearch = new AiWebSearch([], 5) }, Ct);

        Assert.Equal("""{"title":"Developer"}""", response.Text);
        Assert.Equal((2000, 400), (response.InputTokens, response.OutputTokens));
        Assert.Equal(0.0204m, response.EstimatedCostUsd); // 2000 × $0.10 + 400 × $0.50 per million tokens, 2 × $0.01 per search
        Assert.Equal(2, handler.Requests.Count);
        var messages = handler.Requests[1].Body.RootElement.GetProperty("messages").EnumerateArray().ToList();
        Assert.Equal(["user", "assistant"], messages.Select(m => m.GetProperty("role").GetString()));
        Assert.Equal("server_tool_use", messages[1].GetProperty("content")[1].GetProperty("type").GetString());
    }

    [Fact]
    public async Task Search_turn_still_paused_after_the_continuations_is_an_invalid_response()
    {
        var handler = new FakeHandler(_ => Json(HttpStatusCode.OK, SearchMessage("pause_turn", "Ich suche.")));

        var error = await Assert.ThrowsAsync<AiException>(() =>
            CreateProvider(handler).GenerateJsonAsync(Request with { WebSearch = new AiWebSearch([], 5) }, Ct));

        Assert.Equal(AiErrorCodes.InvalidResponse, error.Code);
        Assert.Equal(4, handler.Requests.Count);
    }

    [Fact]
    public async Task Without_effort_setting_no_effort_is_sent()
    {
        var handler = new FakeHandler(_ => Json(HttpStatusCode.OK, Message("{}", "end_turn", 1, 1)));

        await CreateProvider(handler, o => o.Effort = "").GenerateJsonAsync(Request, Ct);

        Assert.False(Assert.Single(handler.Requests).Body.RootElement.GetProperty("output_config").TryGetProperty("effort", out _));
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "authentication_error", AiErrorCodes.AuthFailed)]
    [InlineData(HttpStatusCode.Forbidden, "permission_error", AiErrorCodes.AuthFailed)]
    [InlineData(HttpStatusCode.TooManyRequests, "rate_limit_error", AiErrorCodes.RateLimited)]
    [InlineData(HttpStatusCode.BadRequest, "invalid_request_error", AiErrorCodes.ProviderError)]
    [InlineData(HttpStatusCode.NotFound, "not_found_error", AiErrorCodes.ProviderError)]
    [InlineData(HttpStatusCode.InternalServerError, "api_error", AiErrorCodes.ProviderError)]
    [InlineData((HttpStatusCode)529, "overloaded_error", AiErrorCodes.ProviderError)]
    public async Task Provider_errors_map_to_stable_codes(HttpStatusCode status, string errorType, string expectedCode)
    {
        var handler = new FakeHandler(_ => Json(status, $$$"""{"type":"error","error":{"type":"{{{errorType}}}","message":"Something went wrong"}}"""));

        var error = await Assert.ThrowsAsync<AiException>(() => CreateProvider(handler).GenerateJsonAsync(Request, Ct));

        Assert.Equal(expectedCode, error.Code);
        Assert.DoesNotContain("test-key", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Unreachable_api_is_a_provider_error()
    {
        var handler = new FakeHandler(_ => throw new HttpRequestException("No such host"));

        var error = await Assert.ThrowsAsync<AiException>(() => CreateProvider(handler).GenerateJsonAsync(Request, Ct));

        Assert.Equal(AiErrorCodes.ProviderError, error.Code);
    }

    [Fact]
    public async Task Refusal_is_reported_with_the_answer()
    {
        var handler = new FakeHandler(_ => Json(HttpStatusCode.OK, Message("I can't help with that.", "refusal", 100, 10)));

        var error = await Assert.ThrowsAsync<AiException>(() => CreateProvider(handler).GenerateJsonAsync(Request, Ct));

        Assert.Equal(AiErrorCodes.Refused, error.Code);
        Assert.Equal(("I can't help with that.", 100, 10), (error.Response?.Text, error.Response?.InputTokens, error.Response?.OutputTokens));
    }

    [Fact]
    public async Task Answer_cut_off_at_the_token_limit_is_an_invalid_response()
    {
        var handler = new FakeHandler(_ => Json(HttpStatusCode.OK, Message("""{\"title\":\"Soft""", "max_tokens", 100, 4000)));

        var error = await Assert.ThrowsAsync<AiException>(() => CreateProvider(handler).GenerateJsonAsync(Request, Ct));

        Assert.Equal(AiErrorCodes.InvalidResponse, error.Code);
    }

    [Fact]
    public async Task Without_api_key_the_provider_is_not_configured_and_sends_nothing()
    {
        var handler = new FakeHandler(_ => Json(HttpStatusCode.OK, Message("{}", "end_turn", 1, 1)));
        var provider = CreateProvider(handler, o => o.ApiKey = " ");

        var error = await Assert.ThrowsAsync<AiException>(() => provider.GenerateJsonAsync(Request, Ct));

        Assert.False(provider.IsConfigured);
        Assert.Equal(AiErrorCodes.Unavailable, error.Code);
        Assert.Empty(handler.Requests);
    }

    [Theory]
    [InlineData("claude-haiku-5-5", 200_000, 1000, 0.1025)] // above 100K input tokens the higher Haiku prices apply
    [InlineData("claude-sonnet-5-5", 1_000_000, 100_000, 3.0)]
    [InlineData("claude-opus-5-5", 1000, 1000, 0.024)]
    public void Estimates_cost_from_list_prices(string model, int input, int output, double expected) =>
        Assert.Equal((decimal)expected, ClaudePricing.Estimate(model, input, output));

    [Fact]
    public void Unknown_model_has_no_cost_estimate() => Assert.Null(ClaudePricing.Estimate("claude-unknown", 10, 10));

    private static ClaudeAiProvider CreateProvider(FakeHandler handler, Action<ClaudeOptions>? configure = null)
    {
        var options = new ClaudeOptions { ApiKey = "test-key", MaxRetries = 0 };
        configure?.Invoke(options);
        return new ClaudeAiProvider(new HttpClient(handler), Options.Create(options), Options.Create(new AiOptions { TimeoutSeconds = 30 }));
    }

    private static string Message(string text, string stopReason, int inputTokens, int outputTokens) => $$$"""
        {"id":"msg_test","type":"message","role":"assistant","model":"claude-haiku-5-5",
         "content":[{"type":"text","text":"{{{text}}}"}],"stop_reason":"{{{stopReason}}}","stop_sequence":null,
         "usage":{"input_tokens":{{{inputTokens}}},"output_tokens":{{{outputTokens}}}}}
        """;

    private static string SearchMessage(string stopReason, string before, string? answer = null)
    {
        var answerBlock = answer is null ? "" : ",{\"type\":\"text\",\"text\":\"" + answer + "\"}";
        return $$$"""
        {"id":"msg_test","type":"message","role":"assistant","model":"claude-haiku-5-5",
         "content":[
           {"type":"text","text":"{{{before}}}"},
           {"type":"server_tool_use","id":"srvtoolu_1","name":"web_search","input":{"query":"Developer Beispiel GmbH"}},
           {"type":"web_search_tool_result","tool_use_id":"srvtoolu_1","content":[
             {"type":"web_search_result","url":"https://karriere.example/developer","title":"Developer","encrypted_content":"abc","page_age":null}]}
           {{{answerBlock}}}
         ],
         "stop_reason":"{{{stopReason}}}","stop_sequence":null,
         "usage":{"input_tokens":1000,"output_tokens":200,"server_tool_use":{"web_search_requests":1} } }
        """;
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private sealed record SentRequest(string? ApiKey, JsonDocument Body);

    private sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<SentRequest> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? "{}" : await request.Content.ReadAsStringAsync(cancellationToken);
            // The SDK sends the key as a bearer token (older versions used x-api-key).
            var apiKey = request.Headers.TryGetValues("x-api-key", out var keys) ? keys.Single() : request.Headers.Authorization?.Parameter;
            Requests.Add(new SentRequest(apiKey, JsonDocument.Parse(body)));
            return respond(request);
        }
    }
}
