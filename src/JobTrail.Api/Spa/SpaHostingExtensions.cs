using System.Text.RegularExpressions;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Net.Http.Headers;

namespace JobTrail.Api.Spa;

/// <summary>Serves the Angular build from wwwroot with a fallback to index.html for client-side routes.</summary>
public static partial class SpaHostingExtensions
{
    private const string IndexFile = "index.html";

    private static readonly StaticFileOptions StaticFileOptions = new() { OnPrepareResponse = SetCacheHeaders };

    /// <summary>Static files of the web app. Runs before authentication: the app shell is public, the API is not.</summary>
    public static WebApplication UseSpaStaticFiles(this WebApplication app)
    {
        app.UseStaticFiles(StaticFileOptions);
        return app;
    }

    public static WebApplication MapSpaFallback(this WebApplication app)
    {
        // Unknown API and health paths must stay 404 instead of returning the SPA.
        app.MapFallback("/api/{**path}", () => Results.NotFound()).AllowAnonymous();
        app.MapFallback("/health/{**path}", () => Results.NotFound()).AllowAnonymous();
        // Missing files (paths with an extension) are 404, not 401 from the authorization fallback policy.
        app.MapFallback("{*path:file}", () => Results.NotFound()).AllowAnonymous();
        app.MapFallbackToFile(IndexFile, StaticFileOptions).AllowAnonymous();
        return app;
    }

    private static void SetCacheHeaders(StaticFileResponseContext context)
    {
        var headers = context.Context.Response.GetTypedHeaders();
        var fileName = context.File.Name;

        if (fileName.Equals(IndexFile, StringComparison.OrdinalIgnoreCase))
        {
            // Always revalidate so a new deployment is picked up immediately.
            headers.CacheControl = new CacheControlHeaderValue { NoCache = true };
        }
        else if (HashedAsset().IsMatch(fileName))
        {
            headers.CacheControl = new CacheControlHeaderValue
            {
                Public = true,
                MaxAge = TimeSpan.FromDays(365),
                Extensions = { new NameValueHeaderValue("immutable") },
            };
        }
    }

    /// <summary>Angular output hashing: <c>main-RLRJDAZD.js</c>, <c>styles-G4LXHBEH.css</c>, <c>chunk-ABCD1234.js</c>.</summary>
    [GeneratedRegex(@"-[A-Z0-9]{8}\.(js|css)$")]
    private static partial Regex HashedAsset();
}
