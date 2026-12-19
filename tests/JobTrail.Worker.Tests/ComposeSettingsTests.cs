using System.ComponentModel.DataAnnotations;
using JobTrail.Infrastructure.Mail;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace JobTrail.Worker.Tests;

/// <summary>
/// docker-compose.yml passes optional settings that are not in .env as empty strings
/// (e.g. <c>Mail__Imap__Address: ${JOBTRAIL_MAIL_ADDRESS:-}</c>); the worker must start with them.
/// </summary>
public sealed class ComposeSettingsTests : IDisposable
{
    private readonly string _dataDirectory = Directory.CreateTempSubdirectory("jobtrail-worker-test-").FullName;

    [Fact]
    public async Task Worker_starts_with_the_empty_values_docker_compose_sets()
    {
        string[] emptyInCompose =
        [
            "Ai:Claude:ApiKey",
            "Backup:Directory",
            "Mail:Imap:Host",
            "Mail:Imap:User",
            "Mail:Imap:Address",
            "Mail:Imap:Password",
            "Sources:Adzuna:AppId",
            "Sources:Adzuna:AppKey",
        ];
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Testing");
            b.UseSetting("Storage:DataDirectory", _dataDirectory);
            foreach (var key in emptyInCompose)
            {
                b.UseSetting(key, string.Empty);
            }
        });

        // Starts the host, which validates all options on start.
        using var client = factory.CreateClient();
        var response = await client.GetAsync(new Uri("/health", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.NotNull(response);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void An_empty_mail_address_counts_as_not_set(string address)
    {
        var options = new MailOptions { Address = address };

        Assert.Null(options.Address);
        Assert.Empty(Validate(options));
    }

    [Fact]
    public void A_mail_address_that_is_set_is_still_validated()
    {
        Assert.NotEmpty(Validate(new MailOptions { Address = "not-an-address" }));
        Assert.Empty(Validate(new MailOptions { Address = "jobs@example.org" }));
    }

    private static List<ValidationResult> Validate(MailOptions options)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(options, new ValidationContext(options), results, validateAllProperties: true);
        return results;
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
