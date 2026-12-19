using System.Text.Json;
using JobTrail.Api.Health;
using Microsoft.Extensions.Options;

namespace JobTrail.Api.Updates;

/// <summary>Section <c>Updates</c>: whether JobTrail asks GitHub for new releases.</summary>
public sealed class UpdateOptions
{
    public const string SectionName = "Updates";

    /// <summary>At most once a day, a request to the GitHub API without personal data. Off: no request at all.</summary>
    public bool Check { get; set; } = true;
}

/// <summary>The newest published release of JobTrail.</summary>
public sealed record LatestRelease(string Version, string Url, DateTimeOffset? PublishedAt);

/// <summary>Finds the newest release; null when the check is off or has not succeeded yet.</summary>
public interface IReleaseCheck
{
    Task<LatestRelease?> GetLatestAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Asks the GitHub API for the latest release of the JobTrail repository and keeps the answer for a day (an hour after a
/// failure). Only this fixed address is requested; the request carries no data apart from the running version in the
/// User-Agent. A failure never reaches the user: it is logged, and the app works as before.
/// </summary>
internal sealed partial class GitHubReleaseCheck(
    IHttpClientFactory httpClientFactory,
    IOptions<UpdateOptions> options,
    TimeProvider timeProvider,
    ILogger<GitHubReleaseCheck> logger) : IReleaseCheck, IDisposable
{
    public const string HttpClientName = "ReleaseCheck";

    internal static readonly Uri LatestReleaseUri = new("https://api.github.com/repos/Sandmaann/JobTrail/releases/latest");

    internal static readonly TimeSpan Interval = TimeSpan.FromDays(1);

    internal static readonly TimeSpan RetryInterval = TimeSpan.FromHours(1);

    private const string ReleasePagePrefix = "https://github.com/Sandmaann/JobTrail/releases/";

    private readonly SemaphoreSlim _lock = new(1, 1);
    private LatestRelease? _latest;
    private DateTimeOffset? _nextCheck;

    public async Task<LatestRelease?> GetLatestAsync(CancellationToken cancellationToken)
    {
        if (!options.Value.Check)
        {
            return null;
        }

        await _lock.WaitAsync(cancellationToken);
        try
        {
            var now = timeProvider.GetUtcNow();
            if (_nextCheck is { } next && now < next)
            {
                return _latest;
            }

            try
            {
                // Not tied to the request: a closed browser tab must not count as a failed check.
                _latest = await FetchAsync(CancellationToken.None) ?? _latest;
                _nextCheck = now + Interval;
            }
            catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or JsonException or InvalidDataException)
            {
                LogCheckFailed(logger, exception);
                _nextCheck = now + RetryInterval;
            }

            return _latest;
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<LatestRelease?> FetchAsync(CancellationToken cancellationToken)
    {
        using var client = httpClientFactory.CreateClient(HttpClientName);
        using var response = await client.GetAsync(LatestReleaseUri, cancellationToken);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var json = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        return Parse(json.RootElement);
    }

    /// <summary>Reads tag, page and date of a release; refuses anything that is not a plain version or not a JobTrail page.</summary>
    internal static LatestRelease Parse(JsonElement release)
    {
        var tag = release.TryGetProperty("tag_name", out var t) ? t.GetString() : null;
        var url = release.TryGetProperty("html_url", out var u) ? u.GetString() : null;
        var version = tag?.TrimStart('v');
        if (version is null || !System.Version.TryParse(version, out _) || url is null
            || !url.StartsWith(ReleasePagePrefix, StringComparison.Ordinal))
        {
            throw new InvalidDataException("The latest release has no usable version or page.");
        }

        DateTimeOffset? published = release.TryGetProperty("published_at", out var p) && p.ValueKind == JsonValueKind.String
            && p.TryGetDateTimeOffset(out var date) ? date : null;
        return new LatestRelease(version, url, published);
    }

    /// <summary>True when <paramref name="latest"/> is a higher version than <paramref name="current"/>.</summary>
    internal static bool IsNewer(string latest, string current) =>
        System.Version.TryParse(latest, out var l) && System.Version.TryParse(current, out var c) && l > c;

    public void Dispose() => _lock.Dispose();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Checking for a new JobTrail release failed")]
    private static partial void LogCheckFailed(ILogger logger, Exception exception);

    public static void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<UpdateOptions>()
            .Bind(configuration.GetSection(UpdateOptions.SectionName))
            .ValidateOnStart();
        services.AddHttpClient(HttpClientName, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(10);
            client.DefaultRequestHeaders.UserAgent.ParseAdd($"JobTrail/{VersionEndpoints.Current}");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        });
        services.AddSingleton<IReleaseCheck, GitHubReleaseCheck>();
    }
}
