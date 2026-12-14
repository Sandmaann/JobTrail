using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using JobTrail.Application.Sources;
using JobTrail.Domain.Search;
using Microsoft.Extensions.Options;

namespace JobTrail.Infrastructure.Sources.Adzuna;

/// <summary>
/// The Adzuna job search API (<c>/jobs/de/search/{page}</c>), one search per search term. Adzuna delivers only a
/// shortened description; the link leads to the full posting.
/// </summary>
public sealed partial class AdzunaProvider(HttpClient http, IOptions<AdzunaOptions> options, TimeProvider time) : IJobSourceProvider
{
    public const string SourceName = "Adzuna";
    public const string HttpClientName = "Adzuna";
    private const int PageSize = 50;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly AdzunaOptions _options = options.Value;
    private bool _requested;

    public string Name => SourceName;

    public bool IsEnabled => _options.Enabled && _options.IsConfigured;

    public async Task<IReadOnlyList<SourcePosting>> FetchAsync(SearchProfile profile, CancellationToken cancellationToken)
    {
        var result = new List<SourcePosting>();
        foreach (var term in profile.SearchTerms)
        {
            var count = 0;
            for (var page = 1; count < _options.MaxResultsPerTerm; page++)
            {
                var response = await GetAsync(SearchUrl(term, profile, page), cancellationToken);
                var items = response?.Results ?? [];
                foreach (var item in items.Take(_options.MaxResultsPerTerm - count))
                {
                    if (ToPosting(item.Deserialize<Result>(Json), item.GetRawText()) is { } posting)
                    {
                        result.Add(posting);
                    }

                    count++;
                }

                if (items.Count < PageSize || (response?.Count is { } total && page * PageSize >= total))
                {
                    break;
                }
            }
        }

        return result;
    }

    private string SearchUrl(string term, SearchProfile profile, int page)
    {
        var query = new List<string>
        {
            $"app_id={Uri.EscapeDataString(_options.AppId!)}",
            $"app_key={Uri.EscapeDataString(_options.AppKey!)}",
            $"what={Uri.EscapeDataString(term)}",
            $"max_days_old={_options.PublishedWithinDays}",
            $"results_per_page={PageSize}",
            "content-type=application/json",
        };
        if (profile.Location is { } location)
        {
            query.Add($"where={Uri.EscapeDataString(location)}");
            if (profile.RadiusKm is { } radius)
            {
                query.Add($"distance={radius}");
            }
        }

        return $"search/{page}?{string.Join('&', query)}";
    }

    private static SourcePosting? ToPosting(Result? item, string raw)
    {
        var title = Text(item?.Title);
        var company = Text(item?.Company?.DisplayName);
        if (item is null || string.IsNullOrWhiteSpace(item.Id) || title is null || company is null)
        {
            return null;
        }

        return new SourcePosting(
            item.Id.Trim(),
            title,
            company,
            Url: item.RedirectUrl,
            Location: Text(item.Location?.DisplayName),
            Salary: Salary(item),
            Description: Text(item.Description),
            RawData: raw,
            NeedsResearch: true);
    }

    /// <summary>Advertised salary range; Adzuna's own estimates (<c>salary_is_predicted</c>) are left out.</summary>
    private static string? Salary(Result item)
    {
        if (item.IsSalaryPredicted || (item.SalaryMin is null && item.SalaryMax is null))
        {
            return null;
        }

        static string Euro(decimal value) => value.ToString("#,0", CultureInfo.GetCultureInfo("de-DE")) + " €";
        return item.SalaryMin is { } min && item.SalaryMax is { } max && min != max
            ? $"{Euro(min)} – {Euro(max)}"
            : Euro((item.SalaryMin ?? item.SalaryMax)!.Value);
    }

    /// <summary>Adzuna marks search hits with HTML tags; plain text without them.</summary>
    private static string? Text(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var text = System.Net.WebUtility.HtmlDecode(Tags().Replace(value, string.Empty)).Trim();
        return text.Length == 0 ? null : text;
    }

    private async Task<SearchResponse?> GetAsync(string path, CancellationToken cancellationToken)
    {
        if (_requested && _options.DelayMilliseconds > 0)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(_options.DelayMilliseconds), time, cancellationToken);
        }

        _requested = true;
        using var response = await http.GetAsync(new Uri(new Uri(_options.BaseUrl.TrimEnd('/') + "/"), path), cancellationToken);
        // The status only: the request URL holds the app key.
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"Adzuna answered {(int)response.StatusCode}.", null, response.StatusCode);
        }

        return await response.Content.ReadFromJsonAsync<SearchResponse>(Json, cancellationToken);
    }

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex Tags();

    private sealed record SearchResponse(List<JsonElement>? Results, int? Count);

    private sealed class Result
    {
        public string? Id { get; set; }

        public string? Title { get; set; }

        public string? Description { get; set; }

        [JsonPropertyName("redirect_url")]
        public string? RedirectUrl { get; set; }

        public Named? Company { get; set; }

        public Named? Location { get; set; }

        [JsonPropertyName("salary_min")]
        public decimal? SalaryMin { get; set; }

        [JsonPropertyName("salary_max")]
        public decimal? SalaryMax { get; set; }

        /// <summary>1 when Adzuna estimated the salary; delivered as number or string.</summary>
        [JsonPropertyName("salary_is_predicted")]
        public JsonElement SalaryIsPredicted { get; set; }

        public bool IsSalaryPredicted => SalaryIsPredicted.ValueKind switch
        {
            JsonValueKind.Number => SalaryIsPredicted.GetDecimal() != 0,
            JsonValueKind.String => SalaryIsPredicted.GetString() is "1" or "true",
            JsonValueKind.True => true,
            _ => false,
        };
    }

    private sealed record Named([property: JsonPropertyName("display_name")] string? DisplayName);
}
