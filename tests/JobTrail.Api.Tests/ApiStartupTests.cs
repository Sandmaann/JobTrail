using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Options;

namespace JobTrail.Api.Tests;

public class ApiStartupTests
{
    [Fact]
    public void Starts_with_valid_configuration()
    {
        using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(b => b.UseSetting("Storage:DataDirectory", Path.GetTempPath()));

        using var client = factory.CreateClient();

        Assert.NotNull(client);
    }

    [Fact]
    public void Fails_to_start_without_data_directory()
    {
        using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(b => b.UseSetting("Storage:DataDirectory", string.Empty));

        Assert.Throws<OptionsValidationException>(() => factory.CreateClient());
    }
}
