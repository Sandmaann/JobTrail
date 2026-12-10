using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace JobTrail.Api.Tests.Infrastructure;

/// <summary>Runs the Api against its own temporary data directory.</summary>
public class ApiFactory(string dataDirectory, Action<IWebHostBuilder>? configure = null) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Storage:DataDirectory", dataDirectory);
        configure?.Invoke(builder);
    }
}
