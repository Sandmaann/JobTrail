using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace JobTrail.Application.Capture;

/// <summary>Posting data a page publishes as schema.org <c>JobPosting</c> JSON-LD.</summary>
public sealed record StructuredPosting(string? Title, string? Company, string? Location, string? Remote, string? Salary, string? Description);

/// <summary>What a page yields: its title, its readable text and, if present, structured posting data.</summary>
public sealed record ParsedPage(string? Title, string Text, StructuredPosting? Structured);

/// <summary>
/// Reads a posting from HTML without a browser: schema.org <c>JobPosting</c> JSON-LD when present, otherwise the
/// readable main text. Good enough as AI input; the AI cleans the rest.
/// </summary>
internal static partial class PostingPageParser
{
    public static ParsedPage Parse(string html)
    {
        var title = Clean(Decode(TitleTag().Match(html).Groups[1].Value));
        var structured = FindJobPosting(html);
        var text = structured is not null ? Compose(structured) : MainText(html);
        return new ParsedPage(title, text, structured);
    }

    /// <summary>Plain text of an HTML fragment: block elements become line breaks, list items dashes.</summary>
    public static string HtmlToText(string html)
    {
        var text = Comments().Replace(html, string.Empty);
        text = Invisible().Replace(text, string.Empty);
        text = ListItem().Replace(text, "\n- ");
        text = BlockBoundary().Replace(text, "\n");
        text = AnyTag().Replace(text, string.Empty);
        text = Decode(text);
        var lines = text.Split('\n').Select(l => Spaces().Replace(l, " ").Trim());
        return MultipleBlankLines().Replace(string.Join("\n", lines), "\n\n").Trim();
    }

    private static string MainText(string html)
    {
        var body = Clutter().Replace(html, string.Empty);
        var main = MainElement().Match(body);
        return HtmlToText(main.Success ? main.Groups[1].Value : body);
    }

    private static string Compose(StructuredPosting posting)
    {
        var builder = new StringBuilder();
        void Line(string label, string? value)
        {
            if (value is not null)
            {
                builder.Append(label).Append(": ").Append(value).Append('\n');
            }
        }

        Line("Title", posting.Title);
        Line("Company", posting.Company);
        Line("Location", posting.Location);
        Line("Remote", posting.Remote);
        Line("Salary", posting.Salary);
        if (posting.Description is not null)
        {
            builder.Append('\n').Append(posting.Description);
        }

        return builder.ToString().Trim();
    }

    private static StructuredPosting? FindJobPosting(string html)
    {
        foreach (Match script in JsonLdScript().Matches(html))
        {
            JsonDocument document;
            try
            {
                document = JsonDocument.Parse(script.Groups[1].Value, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
            }
            catch (JsonException)
            {
                continue;
            }

            using (document)
            {
                if (Find(document.RootElement, depth: 0) is { } posting)
                {
                    return Read(posting);
                }
            }
        }

        return null;
    }

    private static JsonElement? Find(JsonElement element, int depth)
    {
        if (depth > 5)
        {
            return null;
        }

        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                if (Find(item, depth + 1) is { } found)
                {
                    return found;
                }
            }

            return null;
        }

        if (element.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (element.TryGetProperty("@type", out var type) && HasType(type, "JobPosting"))
        {
            return element;
        }

        return element.TryGetProperty("@graph", out var graph) ? Find(graph, depth + 1) : null;
    }

    private static bool HasType(JsonElement type, string name) => type.ValueKind switch
    {
        JsonValueKind.String => string.Equals(type.GetString(), name, StringComparison.OrdinalIgnoreCase),
        JsonValueKind.Array => type.EnumerateArray().Any(t => HasType(t, name)),
        _ => false,
    };

    private static StructuredPosting Read(JsonElement posting)
    {
        // Some sites put escaped HTML into the description.
        var html = Text(posting, "description");
        html = html is not null && html.Contains("&lt;", StringComparison.Ordinal) ? WebUtility.HtmlDecode(html) : html;
        var description = html is not null && HtmlToText(html) is { Length: > 0 } text ? text : null;
        var remote = Text(posting, "jobLocationType") is { } locationType && locationType.Contains("TELECOMMUTE", StringComparison.OrdinalIgnoreCase)
            ? "Remote"
            : null;
        return new StructuredPosting(
            Clean(Decode(Text(posting, "title"))),
            Clean(Decode(NameOf(posting, "hiringOrganization"))),
            Clean(Location(posting)),
            remote,
            Clean(Salary(posting)),
            description);
    }

    private static string? Text(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static string? NameOf(JsonElement element, string property)
    {
        if (!element.TryGetProperty(property, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Object => Text(value, "name"),
            JsonValueKind.Array => value.EnumerateArray().Select(v => v.ValueKind == JsonValueKind.Object ? Text(v, "name") : null).FirstOrDefault(n => n is not null),
            _ => null,
        };
    }

    private static string? Location(JsonElement posting)
    {
        if (!posting.TryGetProperty("jobLocation", out var location))
        {
            return null;
        }

        var places = location.ValueKind == JsonValueKind.Array ? location.EnumerateArray().ToList() : [location];
        var names = places.Select(Place).Where(p => p is not null).Distinct().ToList();
        return names.Count == 0 ? null : string.Join("; ", names);
    }

    private static string? Place(JsonElement place)
    {
        if (place.ValueKind == JsonValueKind.String)
        {
            return place.GetString();
        }

        if (place.ValueKind != JsonValueKind.Object || !place.TryGetProperty("address", out var address))
        {
            return place.ValueKind == JsonValueKind.Object ? Text(place, "name") : null;
        }

        if (address.ValueKind == JsonValueKind.String)
        {
            return address.GetString();
        }

        var parts = new[] { Text(address, "addressLocality"), Text(address, "addressRegion"), CountryOf(address) }
            .Select(Clean).Where(p => p is not null).Distinct();
        var joined = string.Join(", ", parts);
        return joined.Length == 0 ? null : joined;
    }

    private static string? CountryOf(JsonElement address) =>
        address.TryGetProperty("addressCountry", out var country)
            ? country.ValueKind == JsonValueKind.Object ? Text(country, "name") : country.ValueKind == JsonValueKind.String ? country.GetString() : null
            : null;

    private static string? Salary(JsonElement posting)
    {
        if (!posting.TryGetProperty("baseSalary", out var salary))
        {
            return null;
        }

        if (salary.ValueKind == JsonValueKind.String)
        {
            return salary.GetString();
        }

        if (salary.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var currency = Text(salary, "currency");
        var value = salary.TryGetProperty("value", out var v) ? v : salary;
        string? amount;
        string? unit = null;
        if (value.ValueKind == JsonValueKind.Object)
        {
            var min = Number(value, "minValue");
            var max = Number(value, "maxValue");
            var single = Number(value, "value");
            amount = min is not null && max is not null && min != max ? $"{min}–{max}" : single ?? min ?? max;
            unit = Text(value, "unitText");
        }
        else
        {
            amount = Number(salary, "value");
        }

        if (amount is null)
        {
            return null;
        }

        return string.Join(" ", new[] { amount, currency, unit is null ? null : $"/ {unit.ToLowerInvariant()}" }.Where(p => p is not null));
    }

    private static string? Number(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) ? value.ValueKind switch
        {
            JsonValueKind.Number => value.GetDecimal().ToString("0.##", CultureInfo.InvariantCulture),
            JsonValueKind.String => value.GetString(),
            _ => null,
        } : null;

    private static string Decode(string? text) => text is null ? string.Empty : WebUtility.HtmlDecode(text);

    /// <summary>Single-line value: whitespace collapsed; empty becomes null.</summary>
    private static string? Clean(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : AnyWhitespace().Replace(text, " ").Trim();

    [GeneratedRegex(@"<title[^>]*>(.*?)</title>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex TitleTag();

    [GeneratedRegex(@"<script[^>]*type\s*=\s*[""']application/ld\+json[""'][^>]*>(.*?)</script>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex JsonLdScript();

    [GeneratedRegex(@"<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex Comments();

    [GeneratedRegex(@"<(head|title|script|style|noscript|svg|template|iframe)\b[^>]*>.*?</\1\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Invisible();

    [GeneratedRegex(@"<(nav|header|footer|aside|form)\b[^>]*>.*?</\1\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Clutter();

    // Greedy: from the first opening to the last closing tag, so nested elements stay inside.
    [GeneratedRegex(@"<(?:main|article)\b[^>]*>(.*)</(?:main|article)\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex MainElement();

    [GeneratedRegex(@"<li\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex ListItem();

    [GeneratedRegex(@"<(br|/?p|/?div|/?h[1-6]|/?ul|/?ol|/?tr|/?table|/?section|/?blockquote|/?dd|/?dt)\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex BlockBoundary();

    [GeneratedRegex(@"<[^>]+>")]
    private static partial Regex AnyTag();

    [GeneratedRegex(@"[ \t\r\f\v ]+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"\s+")]
    private static partial Regex AnyWhitespace();

    [GeneratedRegex(@"\n{3,}")]
    private static partial Regex MultipleBlankLines();
}
