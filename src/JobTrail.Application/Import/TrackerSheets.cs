using System.Globalization;
using System.Text.RegularExpressions;

namespace JobTrail.Application.Import;

/// <summary>One row of the "Bewerbungen" sheet with parsed values; invalid optional values are null with a problem.</summary>
internal sealed record TrackerApplicationRow(
    int Row,
    string Company,
    string? Title,
    string? Location,
    string? Remote,
    string? Source,
    string? Recruiter,
    string? ContactPerson,
    string? ContactInfo,
    string? Url,
    int? PostedSalary,
    int? SalaryExpectation,
    DateOnly? AppliedOn,
    string? Status,
    string? NextStep,
    DateOnly? NextStepDue,
    string? DocumentsSent,
    int? Interest,
    string? Notes,
    List<ImportProblem> Problems);

/// <summary>One row of the "Verlauf" sheet.</summary>
internal sealed record TrackerHistoryRow(
    int Row,
    DateOnly? Date,
    string Company,
    string? Type,
    string? Participant,
    string? Content,
    string? Feedback,
    string? NextStep,
    List<ImportProblem> Problems);

/// <summary>Reads the two tracker sheets: columns by header (case-insensitive, a trailing "(…)" ignored).</summary>
internal static partial class TrackerSheets
{
    public static (List<TrackerApplicationRow> Rows, List<ImportProblem> Problems) ReadApplications(byte[] bytes)
    {
        var file = CsvReader.Read(bytes);
        if (file.Headers.Count == 0)
        {
            return ([], [new ImportProblem(ImportProblemCodes.EmptyFile, "Bewerbungen")]);
        }

        var columns = new Columns(file.Headers);
        var problems = columns.Require("Bewerbungen", "Firma");
        if (problems.Count > 0)
        {
            return ([], problems);
        }

        var rows = file.Rows.Select(r =>
        {
            var cells = new Cells(columns, r);
            return new TrackerApplicationRow(
                r.Number,
                cells.Text("Firma") ?? string.Empty,
                cells.Text("Stelle"),
                cells.Text("Ort"),
                cells.Text("Remote"),
                cells.Text("Quelle"),
                cells.Text("Recruiter / Vermittler"),
                cells.Text("Ansprechpartner"),
                cells.Text("Kontakt"),
                cells.Url("Link Ausschreibung"),
                cells.Euros("Gehalt laut Stelle"),
                cells.Euros("Mein Wunsch genannt"),
                cells.Date("Beworben am"),
                cells.Text("Status"),
                cells.Text("Nächster Schritt"),
                cells.Date("Fällig am"),
                cells.Text("Unterlagen gesendet"),
                cells.Interest("Interesse"),
                cells.Text("Notizen"),
                cells.Problems);
        }).ToList();
        return (rows, []);
    }

    public static (List<TrackerHistoryRow> Rows, List<ImportProblem> Problems) ReadHistory(byte[] bytes)
    {
        var file = CsvReader.Read(bytes);
        if (file.Headers.Count == 0)
        {
            return ([], [new ImportProblem(ImportProblemCodes.EmptyFile, "Verlauf")]);
        }

        var columns = new Columns(file.Headers);
        var problems = columns.Require("Verlauf", "Datum", "Firma");
        if (problems.Count > 0)
        {
            return ([], problems);
        }

        var rows = file.Rows.Select(r =>
        {
            var cells = new Cells(columns, r);
            return new TrackerHistoryRow(
                r.Number,
                cells.Date("Datum"),
                cells.Text("Firma") ?? string.Empty,
                cells.Text("Art"),
                cells.Text("Mit wem"),
                cells.Text("Was ist passiert"),
                cells.Text("Mein Feedback"),
                cells.Text("Nächster Schritt"),
                cells.Problems);
        }).ToList();
        return (rows, []);
    }

    /// <summary>"Gehalt laut Stelle (k€)" → "gehalt laut stelle".</summary>
    internal static string HeaderKey(string header) =>
        Whitespace().Replace(TrailingBrackets().Replace(header, string.Empty), " ").Trim().ToLowerInvariant();

    [GeneratedRegex(@"\s*\([^()]*\)\s*$")]
    private static partial Regex TrailingBrackets();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    private sealed class Columns(IReadOnlyList<string> headers)
    {
        private readonly Dictionary<string, int> _index = headers
            .Select((h, i) => (Key: HeaderKey(h), Index: i))
            .Where(x => x.Key.Length > 0)
            .GroupBy(x => x.Key)
            .ToDictionary(g => g.Key, g => g.First().Index);

        public int? IndexOf(string header) => _index.TryGetValue(HeaderKey(header), out var i) ? i : null;

        public List<ImportProblem> Require(string sheet, params string[] required) =>
            required.Where(h => IndexOf(h) is null).Select(h => new ImportProblem(ImportProblemCodes.MissingColumn, h, sheet)).ToList();
    }

    private sealed class Cells(Columns columns, CsvRow row)
    {
        private static readonly string[] DateFormats = ["d.M.yyyy", "dd.MM.yyyy", "d.M.yy", "yyyy-MM-dd"];

        public List<ImportProblem> Problems { get; } = [];

        public string? Text(string header)
        {
            var index = columns.IndexOf(header);
            var value = index is { } i && i < row.Cells.Count ? row.Cells[i].Trim() : null;
            return string.IsNullOrEmpty(value) ? null : value;
        }

        public DateOnly? Date(string header)
        {
            var text = Text(header);
            if (text is null)
            {
                return null;
            }

            if (DateOnly.TryParseExact(text, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                return date;
            }

            Problems.Add(new ImportProblem(ImportProblemCodes.InvalidDate, header, text));
            return null;
        }

        /// <summary>Full euros like "80000", "80.000" or "80 000 €".</summary>
        public int? Euros(string header)
        {
            var text = Text(header);
            if (text is null)
            {
                return null;
            }

            var clean = Separators().Replace(text.Replace("EUR", string.Empty, StringComparison.OrdinalIgnoreCase), string.Empty);
            if (int.TryParse(clean, NumberStyles.None, CultureInfo.InvariantCulture, out var euros))
            {
                return euros;
            }

            Problems.Add(new ImportProblem(ImportProblemCodes.InvalidNumber, header, text));
            return null;
        }

        public int? Interest(string header)
        {
            var text = Text(header);
            if (text is null)
            {
                return null;
            }

            if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value is >= 1 and <= 5)
            {
                return value;
            }

            Problems.Add(new ImportProblem(ImportProblemCodes.InvalidInterest, header, text));
            return null;
        }

        public string? Url(string header)
        {
            var text = Text(header);
            if (text is null)
            {
                return null;
            }

            if (Uri.TryCreate(text, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            {
                return text;
            }

            Problems.Add(new ImportProblem(ImportProblemCodes.InvalidUrl, header, text));
            return null;
        }
    }

    /// <summary>Thousands separators, spaces and the euro sign.</summary>
    [GeneratedRegex(@"[.\s\u00a0€]")]
    private static partial Regex Separators();
}
