using System.Reflection;
using JobTrail.Api.Updates;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;

namespace JobTrail.Api.Health;

/// <summary>
/// The running version of JobTrail and, when the update check is on and has succeeded, the newest release.
/// <c>UpdateAvailable</c> is true when that release is newer than the running version.
/// </summary>
public sealed record AppVersion(string Version, bool UpdateCheck, LatestRelease? Latest, bool UpdateAvailable);

public static class VersionEndpoints
{
    /// <summary>From <c>Version</c> in <c>Directory.Build.props</c>, without build metadata.</summary>
    public static string Current { get; } =
        typeof(VersionEndpoints).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!
            .InformationalVersion.Split('+')[0];

    public static IEndpointRouteBuilder MapVersionEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/version", GetVersionAsync).WithTags("Version").WithName("GetVersion");
        return app;
    }

    internal static async Task<Ok<AppVersion>> GetVersionAsync(
        IReleaseCheck releaseCheck, IOptions<UpdateOptions> options, CancellationToken cancellationToken)
    {
        var latest = await releaseCheck.GetLatestAsync(cancellationToken);
        return TypedResults.Ok(new AppVersion(
            Current, options.Value.Check, latest, latest is not null && GitHubReleaseCheck.IsNewer(latest.Version, Current)));
    }
}
