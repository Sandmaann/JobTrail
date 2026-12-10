using JobTrail.Api.Tests.Infrastructure;
using Microsoft.Extensions.Options;

namespace JobTrail.Api.Tests;

public sealed class ApiStartupTests : IDisposable
{
    private readonly TempDataDirectory _data = new();

    [Fact]
    public void Starts_with_valid_configuration()
    {
        using var factory = new ApiFactory(_data.Path);

        using var client = factory.CreateClient();

        Assert.NotNull(client);
    }

    [Fact]
    public void Fails_to_start_without_data_directory()
    {
        using var factory = new ApiFactory(string.Empty);

        Assert.Throws<OptionsValidationException>(() => factory.CreateClient());
    }

    public void Dispose() => _data.Dispose();
}
