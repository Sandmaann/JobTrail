using System.Net;
using System.Net.Http.Json;
using JobTrail.Api.Ai;
using JobTrail.Api.Tests.Infrastructure;

namespace JobTrail.Api.Tests.Ai;

public sealed class ServiceStatusEndpointTests : IDisposable
{
    private readonly TempDataDirectory _data = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _data.Dispose();

    [Theory]
    [InlineData("", "", false, false)]
    [InlineData("true", "", true, false)]
    [InlineData("", "true", false, true)]
    public async Task Tells_which_services_are_set_up(string mailbox, string adzuna, bool hasMailbox, bool hasAdzuna)
    {
        await using var factory = new ApiFactory(_data.Path, builder =>
        {
            builder.UseSetting("Services:Mailbox", mailbox);
            builder.UseSetting("Services:Adzuna", adzuna);
        });
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/services", Ct)).StatusCode);
        (await client.PostAsJsonAsync("/api/setup/", new { email = "alex@example.org", password = "correct horse battery" }, Ct))
            .EnsureSuccessStatusCode();

        var status = await client.GetFromJsonAsync<ServiceStatus>("/api/services", Ct);

        Assert.Equal(new ServiceStatus(Ai: false, hasMailbox, hasAdzuna), status);
    }
}
