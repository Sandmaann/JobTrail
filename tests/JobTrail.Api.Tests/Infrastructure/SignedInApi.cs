using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace JobTrail.Api.Tests.Infrastructure;

/// <summary>An Api on a fresh data directory with the single user set up and signed in.</summary>
public sealed class SignedInApi : IAsyncDisposable
{
    private readonly TempDataDirectory _data = new();

    private SignedInApi()
    {
        Factory = new ApiFactory(_data.Path);
        Client = Factory.CreateClient();
        Anonymous = Factory.CreateClient();
    }

    /// <summary>Serializer options matching the Api (enums as text).</summary>
    public static JsonSerializerOptions Json { get; } = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public ApiFactory Factory { get; }

    /// <summary>The temporary data directory of this Api.</summary>
    public string DataDirectory => _data.Path;

    public HttpClient Client { get; }

    /// <summary>A client without a session cookie.</summary>
    public HttpClient Anonymous { get; }

    public static async Task<SignedInApi> StartAsync(CancellationToken cancellationToken)
    {
        var api = new SignedInApi();
        var response = await api.Client.PostAsJsonAsync(
            "/api/setup/", new { email = "alex@example.org", password = "correct horse battery" }, cancellationToken);
        response.EnsureSuccessStatusCode();
        return api;
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        Anonymous.Dispose();
        await Factory.DisposeAsync();
        _data.Dispose();
    }
}

public static class HttpResponseExtensions
{
    public static async Task<T> ReadAsync<T>(this HttpResponseMessage response, CancellationToken cancellationToken)
    {
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<T>(SignedInApi.Json, cancellationToken))!;
    }

    /// <summary>The <c>code</c> extension of a problem response.</summary>
    public static async Task<string?> ProblemCodeAsync(this HttpResponseMessage response, CancellationToken cancellationToken)
    {
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        return json.RootElement.TryGetProperty("code", out var code) ? code.GetString() : null;
    }
}
