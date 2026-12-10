using System.Reflection;

namespace JobTrail.Domain.Tests;

public class DomainArchitectureTests
{
    [Fact]
    public void Domain_references_only_the_base_class_library()
    {
        var domain = Assembly.Load("JobTrail.Domain");

        var references = domain.GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Where(name => name != "netstandard" && !name.StartsWith("System", StringComparison.Ordinal));

        Assert.Empty(references);
    }
}
