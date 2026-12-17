using System.Net;
using System.Net.Http.Json;
using JobTrail.Api.Tests.Infrastructure;
using JobTrail.Application.Documents;
using JobTrail.Domain.Documents;

namespace JobTrail.Api.Tests.Documents;

public sealed class DocumentSettingsEndpointTests : IAsyncLifetime
{
    private const string Url = "/api/document-settings";
    private SignedInApi _api = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => _api = await SignedInApi.StartAsync(Ct);

    public async ValueTask DisposeAsync() => await _api.DisposeAsync();

    [Fact]
    public async Task Network_path_is_empty_until_saved() => Assert.Null(await GetAsync());

    [Theory]
    [InlineData(@" \\NAS\JobTrail-Dokumente\ ", @"\\NAS\JobTrail-Dokumente")]
    [InlineData("smb://nas/dokumente//", "smb://nas/dokumente")]
    [InlineData("  ", null)]
    [InlineData("/", null)]
    public async Task Network_path_is_saved_without_a_separator_at_the_end(string input, string? expected)
    {
        (await PutAsync(@"\\OLD\path")).EnsureSuccessStatusCode();
        (await PutAsync(input)).EnsureSuccessStatusCode();

        Assert.Equal(expected, await GetAsync());
    }

    [Fact]
    public async Task Too_long_network_path_is_rejected_and_changes_nothing()
    {
        (await PutAsync(@"\\NAS\docs")).EnsureSuccessStatusCode();

        var response = await PutAsync(new string('x', DocumentSettings.MaxNetworkPathLength + 1));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(@"\\NAS\docs", await GetAsync());
    }

    private async Task<string?> GetAsync() =>
        (await _api.Client.GetFromJsonAsync<DocumentSettingsDto>(Url, Ct))!.NetworkPath;

    private Task<HttpResponseMessage> PutAsync(string? path) =>
        _api.Client.PutAsJsonAsync(Url, new DocumentSettingsDto(path), Ct);
}
