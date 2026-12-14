namespace JobTrail.Api.Security;

/// <summary>Security headers on every response: content security policy, no framing, no MIME sniffing, no referrer.</summary>
public static class SecurityHeaders
{
    /// <summary>
    /// Everything from the app's own origin. Styles also inline, because Angular and Angular Material add style elements
    /// and attributes at runtime; scripts only from files (the build has no inline script).
    /// </summary>
    public const string ContentSecurityPolicy =
        "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self' data:; "
        + "connect-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

    public static WebApplication UseSecurityHeaders(this WebApplication app)
    {
        app.Use((context, next) =>
        {
            // On starting, so the headers survive the exception handler, which clears the response before writing errors.
            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;
                headers.ContentSecurityPolicy = ContentSecurityPolicy;
                headers.XContentTypeOptions = "nosniff";
                headers.XFrameOptions = "DENY";
                headers["Referrer-Policy"] = "no-referrer";
                return Task.CompletedTask;
            });
            return next(context);
        });
        return app;
    }
}
