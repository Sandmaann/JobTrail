using System.Reflection;

namespace JobTrail.Application.Tests;

public class ApplicationArchitectureTests
{
    // EF Core itself is allowed (data access through IJobTrailDbContext), the database provider is not.
    // AI provider SDKs belong to their provider implementation in Infrastructure.
    [Theory]
    [InlineData("JobTrail.Infrastructure")]
    [InlineData("JobTrail.Api")]
    [InlineData("JobTrail.Worker")]
    [InlineData("Microsoft.EntityFrameworkCore.Sqlite")]
    [InlineData("Microsoft.EntityFrameworkCore.Relational")]
    [InlineData("Microsoft.Data.Sqlite")]
    [InlineData("Microsoft.AspNetCore")]
    [InlineData("Anthropic")]
    public void Application_does_not_reference_outer_layers_or_frameworks(string forbiddenPrefix)
    {
        var application = Assembly.Load("JobTrail.Application");

        var offending = application.GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Where(name => name.StartsWith(forbiddenPrefix, StringComparison.Ordinal));

        Assert.Empty(offending);
    }
}
