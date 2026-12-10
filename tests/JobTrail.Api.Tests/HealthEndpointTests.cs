using System.Net;
using JobTrail.Api.Tests.Infrastructure;

namespace JobTrail.Api.Tests;

public sealed class HealthEndpointTests : IDisposable
{
    private readonly TempDataDirectory _data = new();

    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task Reports_healthy_after_startup_without_details(string path)
    {
        using var factory = new ApiFactory(_data.Path);
        using var client = factory.CreateClient();

        var response = await client.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    public void Dispose() => _data.Dispose();
}
