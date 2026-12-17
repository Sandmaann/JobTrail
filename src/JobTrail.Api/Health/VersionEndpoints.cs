using System.Reflection;
using Microsoft.AspNetCore.Http.HttpResults;

namespace JobTrail.Api.Health;

/// <summary>The running version of JobTrail.</summary>
public sealed record AppVersion(string Version);

public static class VersionEndpoints
{
    /// <summary>From <c>Version</c> in <c>Directory.Build.props</c>, without build metadata.</summary>
    public static string Current { get; } =
        typeof(VersionEndpoints).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!
            .InformationalVersion.Split('+')[0];

    public static IEndpointRouteBuilder MapVersionEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/version", GetVersion).WithTags("Version").WithName("GetVersion");
        return app;
    }

    internal static Ok<AppVersion> GetVersion() => TypedResults.Ok(new AppVersion(Current));
}
