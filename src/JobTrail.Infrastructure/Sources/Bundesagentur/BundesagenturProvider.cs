using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using JobTrail.Application.Sources;
using JobTrail.Domain.Search;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JobTrail.Infrastructure.Sources.Bundesagentur;

/// <summary>
/// The job search of the Bundesagentur für Arbeit: search (<c>pc/v6/jobs</c>) per search term, full description of new
/// postings from <c>pc/v4/jobdetails</c>. Requests are sequential with a pause in between.
/// </summary>
public sealed partial class BundesagenturProvider(
    HttpClient http,
    IOptions<BundesagenturOptions> options,
    TimeProvider time,
    ILogger<BundesagenturProvider> logger) : IJobSourceProvider
{
    public const string SourceName = "Bundesagentur";
    public const string HttpClientName = "Bundesagentur";
    private const int PageSize = 25;
    private const string PublicDetailUrl = "https://www.arbeitsagentur.de/jobsuche/jobdetail/";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly BundesagenturOptions _options = options.Value;
    private bool _requested;

    public string Name => SourceName;

    public bool IsEnabled => _options.Enabled;

    public async Task<IReadOnlyList<SourcePosting>> FetchAsync(SearchProfile profile, CancellationToken cancellationToken)
    {
        var result = new List<SourcePosting>();
        foreach (var term in profile.SearchTerms)
        {
            var count = 0;
            for (var page = 1; count < _options.MaxResultsPerTerm; page++)
            {
                var response = await GetAsync<SearchResponse>(SearchUrl(term, profile, page), cancellationToken);
                var items = response?.Ergebnisliste ?? [];
                foreach (var item in items.Take(_options.MaxResultsPerTerm - count))
                {
                    if (ToPosting(item.Deserialize<SearchItem>(Json), item.GetRawText()) is { } posting)
                    {
                        result.Add(posting);
                    }

                    count++;
                }

                if (items.Count < PageSize || page * PageSize >= (response?.MaxErgebnisse ?? 0))
                {
                    break;
                }
            }
        }

        return result;
    }

    public async Task<SourcePosting> LoadDetailsAsync(SourcePosting posting, CancellationToken cancellationToken)
    {
        if (!_options.LoadDetails)
        {
            return posting;
        }

        try
        {
            var id = Convert.ToBase64String(Encoding.UTF8.GetBytes(posting.ExternalId));
            using var response = await SendAsync($"pc/v4/jobdetails/{Uri.EscapeDataString(id)}", cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                LogDetailsFailed((int)response.StatusCode);
                return posting;
            }

            var raw = await response.Content.ReadAsStringAsync(cancellationToken);
            var details = JsonSerializer.Deserialize<JobDetails>(raw, Json);
            return string.IsNullOrWhiteSpace(details?.StellenangebotsBeschreibung)
                ? posting
                : posting with { Description = details.StellenangebotsBeschreibung.Trim(), RawData = raw };
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            LogDetailsError(ex);
            return posting;
        }
    }

    private string SearchUrl(string term, SearchProfile profile, int page)
    {
        var query = new List<string>
        {
            $"was={Uri.EscapeDataString(term)}",
            "angebotsart=1",
            $"veroeffentlichtseit={_options.PublishedWithinDays}",
            $"size={PageSize}",
            $"page={page}",
        };
        if (profile.Location is { } location)
        {
            query.Add($"wo={Uri.EscapeDataString(location)}");
            if (profile.RadiusKm is { } radius)
            {
                query.Add($"umkreis={radius}");
            }
        }

        return "pc/v6/jobs?" + string.Join('&', query);
    }

    private static SourcePosting? ToPosting(SearchItem? item, string raw)
    {
        if (item is null || string.IsNullOrWhiteSpace(item.Referenznummer) || string.IsNullOrWhiteSpace(item.StellenangebotsTitel)
            || string.IsNullOrWhiteSpace(item.Firma))
        {
            return null;
        }

        var address = item.Stellenlokationen?.FirstOrDefault()?.Adresse;
        var location = string.Join(' ', new[] { address?.Plz, address?.Ort }.Where(p => !string.IsNullOrWhiteSpace(p)));
        return new SourcePosting(
            item.Referenznummer.Trim(),
            item.StellenangebotsTitel.Trim(),
            item.Firma.Trim(),
            Url: string.IsNullOrWhiteSpace(item.ExterneUrl) ? PublicDetailUrl + Uri.EscapeDataString(item.Referenznummer.Trim()) : item.ExterneUrl.Trim(),
            Location: location.Length == 0 ? null : location,
            Remote: item.Homeofficemoeglich == true ? "Homeoffice möglich" : null,
            DistanceKm: item.Entfernung,
            RawData: raw);
    }

    private async Task<T?> GetAsync<T>(string path, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(path, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(Json, cancellationToken);
    }

    private async Task<HttpResponseMessage> SendAsync(string path, CancellationToken cancellationToken)
    {
        if (_requested && _options.DelayMilliseconds > 0)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(_options.DelayMilliseconds), time, cancellationToken);
        }

        _requested = true;
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(new Uri(_options.BaseUrl.TrimEnd('/') + "/"), path));
        request.Headers.Add("X-API-Key", _options.ApiKey);
        return await http.SendAsync(request, cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Bundesagentur details answered {Status}; keeping the short posting")]
    private partial void LogDetailsFailed(int status);

    [LoggerMessage(Level = LogLevel.Information, Message = "Bundesagentur details could not be loaded; keeping the short posting")]
    private partial void LogDetailsError(Exception exception);

    private sealed record SearchResponse(List<JsonElement>? Ergebnisliste, int? MaxErgebnisse);

    private sealed class SearchItem
    {
        public string? Referenznummer { get; set; }

        public string? StellenangebotsTitel { get; set; }

        public string? Firma { get; set; }

        [JsonPropertyName("externeURL")]
        public string? ExterneUrl { get; set; }

        public bool? Homeofficemoeglich { get; set; }

        public double? Entfernung { get; set; }

        public List<Lokation>? Stellenlokationen { get; set; }
    }

    private sealed record Lokation(Adresse? Adresse);

    private sealed record Adresse(string? Plz, string? Ort);

    private sealed record JobDetails(string? StellenangebotsBeschreibung);
}
