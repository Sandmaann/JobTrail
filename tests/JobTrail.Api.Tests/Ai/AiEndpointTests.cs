using System.Net;
using System.Net.Http.Json;
using JobTrail.Api.Errors;
using JobTrail.Api.Tests.Infrastructure;
using JobTrail.Application.Ai;
using JobTrail.Domain.Ai;
using JobTrail.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace JobTrail.Api.Tests.Ai;

public sealed class AiEndpointTests : IDisposable
{
    private readonly TempDataDirectory _data = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Without_api_key_ai_is_not_available()
    {
        await using var api = await SignedInApi.StartAsync(Ct);

        var status = await (await api.Client.GetAsync("/api/ai/status", Ct)).ReadAsync<AiStatus>(Ct);

        Assert.Equal(new AiStatus(false, null, null), status);
    }

    [Fact]
    public async Task With_api_key_claude_is_available_with_the_configured_model()
    {
        using var client = await SignedInClientAsync(builder => builder.UseSetting("Ai:Claude:ApiKey", "test-key"));

        var status = await (await client.GetAsync("/api/ai/status", Ct)).ReadAsync<AiStatus>(Ct);

        Assert.Equal(new AiStatus(true, "Claude", "claude-haiku-5-5"), status);
    }

    [Fact]
    public async Task Provider_none_turns_ai_off_even_with_api_key()
    {
        using var client = await SignedInClientAsync(builder => builder
            .UseSetting("Ai:Provider", "None")
            .UseSetting("Ai:Claude:ApiKey", "test-key"));

        var status = await (await client.GetAsync("/api/ai/status", Ct)).ReadAsync<AiStatus>(Ct);

        Assert.False(status.Available);
    }

    [Theory]
    [InlineData("Ai:Provider", "Unknown")]
    [InlineData("Ai:TimeoutSeconds", "0")]
    [InlineData("Ai:LogRetentionDays", "0")]
    [InlineData("Ai:Claude:Model", "")]
    [InlineData("Ai:Claude:Effort", "extreme")]
    public void Invalid_ai_settings_fail_on_startup(string key, string value)
    {
        using var factory = new ApiFactory(_data.Path, builder => builder.UseSetting(key, value));

        Assert.Throws<OptionsValidationException>(() => factory.CreateClient());
    }

    [Fact]
    public async Task Deleting_the_log_removes_all_entries()
    {
        await using var api = await SignedInApi.StartAsync(Ct);
        using (var scope = api.Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JobTrailDbContext>();
            db.AiCallLogs.Add(new AiCallLog(new AiCallData("capture", null, null, "Fake", "fake-model", "Instructions", "Input"), DateTimeOffset.UtcNow));
            await db.SaveChangesAsync(Ct);
        }

        var response = await api.Client.DeleteAsync("/api/ai/log", Ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        using var check = api.Factory.Services.CreateScope();
        Assert.False(await check.ServiceProvider.GetRequiredService<JobTrailDbContext>().AiCallLogs.AnyAsync(Ct));
    }

    [Fact]
    public async Task Ai_endpoints_require_sign_in()
    {
        await using var api = await SignedInApi.StartAsync(Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Anonymous.GetAsync("/api/ai/status", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Anonymous.DeleteAsync("/api/ai/log", Ct)).StatusCode);
    }

    [Theory]
    [InlineData(AiErrorCodes.Unavailable, HttpStatusCode.ServiceUnavailable)]
    [InlineData(AiErrorCodes.AuthFailed, HttpStatusCode.BadGateway)]
    [InlineData(AiErrorCodes.RateLimited, HttpStatusCode.TooManyRequests)]
    [InlineData(AiErrorCodes.Timeout, HttpStatusCode.GatewayTimeout)]
    [InlineData(AiErrorCodes.ProviderError, HttpStatusCode.BadGateway)]
    [InlineData(AiErrorCodes.Refused, HttpStatusCode.UnprocessableEntity)]
    [InlineData(AiErrorCodes.InvalidResponse, HttpStatusCode.BadGateway)]
    public void Ai_error_codes_map_to_http_status(string code, HttpStatusCode expected) =>
        Assert.Equal((int)expected, ServiceExceptionHandler.AiStatusCode(code));

    private async Task<HttpClient> SignedInClientAsync(Action<IWebHostBuilder> configure)
    {
        var factory = new ApiFactory(_data.Path, configure);
        _factories.Add(factory);
        var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/setup/", new { email = "alex@example.org", password = "correct horse battery" }, Ct);
        response.EnsureSuccessStatusCode();
        return client;
    }

    private readonly List<ApiFactory> _factories = [];

    public void Dispose()
    {
        foreach (var factory in _factories)
        {
            factory.Dispose();
        }

        _data.Dispose();
    }
}
