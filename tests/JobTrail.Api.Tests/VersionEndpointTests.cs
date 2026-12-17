using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Xml.Linq;
using JobTrail.Api.Health;
using JobTrail.Api.Tests.Infrastructure;

namespace JobTrail.Api.Tests;

public sealed class VersionEndpointTests : IDisposable
{
    private readonly TempDataDirectory _data = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _data.Dispose();

    [Fact]
    public async Task Returns_the_version_only_after_login()
    {
        await using var factory = new ApiFactory(_data.Path);
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/version", Ct)).StatusCode);
        (await client.PostAsJsonAsync("/api/setup/", new { email = "alex@example.org", password = "correct horse battery" }, Ct))
            .EnsureSuccessStatusCode();

        var version = await client.GetFromJsonAsync<AppVersion>("/api/version", Ct);

        Assert.Matches(@"^\d+\.\d+\.\d+$", version!.Version);
    }

    /// <summary>A release has one version for app, worker and extension, and an entry in the changelog.</summary>
    [Fact]
    public void App_extension_and_changelog_have_the_same_version()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root!.FullName, "CHANGELOG.md")))
        {
            root = root.Parent;
        }
        string Read(string path) => File.ReadAllText(Path.Combine(root.FullName, path));

        using var package = JsonDocument.Parse(Read("extension/package.json"));

        Assert.Equal(VersionEndpoints.Current, XDocument.Parse(Read("Directory.Build.props")).Descendants("Version").Single().Value);
        Assert.Equal(VersionEndpoints.Current, package.RootElement.GetProperty("version").GetString());
        Assert.Contains($"## {VersionEndpoints.Current} ", Read("CHANGELOG.md"), StringComparison.Ordinal);
    }
}
