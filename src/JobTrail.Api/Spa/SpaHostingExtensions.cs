using System.Text.RegularExpressions;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Net.Http.Headers;

namespace JobTrail.Api.Spa;

/// <summary>Serves the Angular build from wwwroot with a fallback to index.html for client-side routes.</summary>
public static partial class SpaHostingExtensions
{
    private const string IndexFile = "index.html";

    public static WebApplication MapSpa(this WebApplication app)
    {
        var staticFileOptions = new StaticFileOptions { OnPrepareResponse = SetCacheHeaders };

        app.UseStaticFiles(staticFileOptions);

        // Unknown API and health paths must stay 404 instead of returning the SPA.
        app.MapFallback("/api/{**path}", () => Results.NotFound());
        app.MapFallback("/health/{**path}", () => Results.NotFound());
        app.MapFallbackToFile(IndexFile, staticFileOptions);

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
