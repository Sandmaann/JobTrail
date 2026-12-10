using System.Net;
using JobTrail.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace JobTrail.Worker.Tests;

public sealed class WorkerHealthEndpointTests : IDisposable
{
    private readonly string _dataDirectory = Directory.CreateTempSubdirectory("jobtrail-worker-test-").FullName;

    [Fact]
    public async Task Is_unhealthy_until_the_database_is_migrated_then_healthy()
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Testing");
            b.UseSetting("Storage:DataDirectory", _dataDirectory);
        });
        using var client = factory.CreateClient();

        var before = await client.GetAsync(new Uri("/health", UriKind.Relative), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, before.StatusCode);

        // The Api normally does this; the worker polls and becomes ready.
        await factory.Services.MigrateDatabaseAsync(TestContext.Current.CancellationToken);
        var deadline = DateTime.UtcNow.AddSeconds(15);
        HttpResponseMessage after;
        do
        {
            await Task.Delay(250, TestContext.Current.CancellationToken);
            after = await client.GetAsync(new Uri("/health", UriKind.Relative), TestContext.Current.CancellationToken);
        }
        while (after.StatusCode != HttpStatusCode.OK && DateTime.UtcNow < deadline);

        Assert.Equal(HttpStatusCode.OK, after.StatusCode);
        Assert.Equal("Healthy", await after.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(_dataDirectory, recursive: true);
        }
        catch (IOException)
        {
            // Best effort.
        }
    }
}
