using System.Net.Http.Headers;
using System.Text;
using JobTrail.Application.Capture;
using JobTrail.Application.Common;
using Microsoft.Extensions.DependencyInjection;

namespace JobTrail.Infrastructure.Web;

/// <summary>Loads one HTML page: public addresses only, at most a few redirects, a timeout and a size limit, no retries.</summary>
internal sealed class WebPageFetcher(HttpClient httpClient) : IWebPageFetcher
{
    public const string HttpClientName = "PageFetcher";

    internal const int MaxBytes = 3 * 1024 * 1024;

    internal static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    private static readonly string[] HtmlTypes = ["text/html", "application/xhtml+xml"];

    // Older German sites still send windows-1252 or iso-8859-15.
    static WebPageFetcher() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public static void Register(IServiceCollection services)
    {
        services.AddHttpClient(HttpClientName, client =>
            {
                client.Timeout = Timeout;
                // A plain browser-like client name; no details about the user or the installation.
                client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (compatible; JobTrail)");
                client.DefaultRequestHeaders.Accept.ParseAdd("text/html,application/xhtml+xml;q=0.9,*/*;q=0.5");
                client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("de-DE,de;q=0.9,en;q=0.8");
            })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                ConnectCallback = PublicAddressFilter.ConnectAsync,
                // A proxy would bypass the address check.
                UseProxy = false,
                AllowAutoRedirect = true,
                MaxAutomaticRedirections = 5,
                AutomaticDecompression = System.Net.DecompressionMethods.All,
                UseCookies = false,
            });
        services.AddScoped<IWebPageFetcher>(sp => new WebPageFetcher(sp.GetRequiredService<IHttpClientFactory>().CreateClient(HttpClientName)));
    }

    public async Task<FetchedPage> FetchAsync(Uri url, CancellationToken cancellationToken)
    {
        if (url.Scheme != Uri.UriSchemeHttps && url.Scheme != Uri.UriSchemeHttp)
        {
            throw NotAllowed();
        }

        try
        {
            using var response = await httpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            var finalUrl = response.RequestMessage?.RequestUri ?? url;
            if (finalUrl.Scheme != Uri.UriSchemeHttps && finalUrl.Scheme != Uri.UriSchemeHttp)
            {
                throw NotAllowed();
            }

            if (!response.IsSuccessStatusCode)
            {
                throw Failed($"The page answered with status {(int)response.StatusCode}.");
            }

            var mediaType = response.Content.Headers.ContentType?.MediaType;
            if (mediaType is not null && !HtmlTypes.Contains(mediaType, StringComparer.OrdinalIgnoreCase))
            {
                throw Failed($"The link is not a web page ({mediaType}).");
            }

            if (response.Content.Headers.ContentLength > MaxBytes)
            {
                throw Failed("The page is too large.");
            }

            var bytes = await ReadLimitedAsync(response.Content, cancellationToken);
            return new FetchedPage(finalUrl, Decode(bytes, response.Content.Headers.ContentType));
        }
        catch (HttpRequestException e) when (Blocked(e))
        {
            throw NotAllowed();
        }
        catch (HttpRequestException)
        {
            throw Failed("The page could not be reached.");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw Failed("The page did not answer in time.");
        }
    }

    private static async Task<byte[]> ReadLimitedAsync(HttpContent content, CancellationToken cancellationToken)
    {
        await using var stream = await content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > MaxBytes)
            {
                throw Failed("The page is too large.");
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    private static string Decode(byte[] bytes, MediaTypeHeaderValue? contentType)
    {
        Encoding encoding = Encoding.UTF8;
        if (contentType?.CharSet is { Length: > 0 } charset)
        {
            try
            {
                encoding = Encoding.GetEncoding(charset.Trim('"'));
            }
            catch (ArgumentException)
            {
                // Unknown charset: UTF-8 is the most likely.
            }
        }

        return encoding.GetString(bytes);
    }

    private static bool Blocked(Exception e) =>
        e is BlockedAddressException || (e.InnerException is not null && Blocked(e.InnerException));

    private static UnprocessableException NotAllowed() =>
        new(LinkErrorCodes.NotAllowed, "Only links to public http and https pages can be loaded.");

    private static UnprocessableException Failed(string message) => new(LinkErrorCodes.FetchFailed, message);
}
