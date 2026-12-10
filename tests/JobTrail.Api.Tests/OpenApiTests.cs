using System.Net;
using JobTrail.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;

namespace JobTrail.Api.Tests;

public sealed class OpenApiTests : IDisposable
{
    private readonly TempDataDirectory _data = new();

    [Fact]
    public async Task Serves_the_document_in_development()
    {
        using var factory = new ApiFactory(_data.Path).WithWebHostBuilder(b => b.UseEnvironment("Development"));
        using var client = factory.CreateClient();

        var response = await client.GetAsync(new Uri("/openapi/v1.json", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("JobTrail API", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Does_not_serve_the_document_outside_development()
    {
        using var factory = new ApiFactory(_data.Path);
        using var client = factory.CreateClient();

        var response = await client.GetAsync(new Uri("/openapi/v1.json", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    public void Dispose() => _data.Dispose();
}
