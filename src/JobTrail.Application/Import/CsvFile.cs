using System.Text;

namespace JobTrail.Application.Import;

/// <summary>A parsed CSV file: header cells and data rows with their spreadsheet row number (header = row 1).</summary>
internal sealed record CsvFile(IReadOnlyList<string> Headers, IReadOnlyList<CsvRow> Rows);

internal sealed record CsvRow(int Number, IReadOnlyList<string> Cells);

/// <summary>
/// Reads spreadsheet CSV exports: UTF-8 (with or without BOM) or Windows-1252, separated by semicolon, comma or tab
/// (detected from the header line), with quoted cells that may contain separators, <c>""</c> and line breaks.
/// </summary>
internal static class CsvReader
{
    private static readonly char[] Separators = [';', ',', '\t'];

    static CsvReader() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public static CsvFile Read(byte[] bytes)
    {
        var records = Parse(Decode(bytes)).Where(r => r.Cells.Any(c => c.Length > 0)).ToList();
        if (records.Count == 0)
        {
            return new CsvFile([], []);
        }

        var headers = records[0].Cells.Select(h => h.Trim()).ToList();
        var rows = records.Skip(1).Select(r => new CsvRow(r.Number, r.Cells)).ToList();
        return new CsvFile(headers, rows);
    }

    internal static string Decode(byte[] bytes)
    {
        if (bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble))
        {
            return Encoding.UTF8.GetString(bytes, Encoding.UTF8.Preamble.Length, bytes.Length - Encoding.UTF8.Preamble.Length);
        }

        try
        {
            return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            return Encoding.GetEncoding(1252).GetString(bytes);
        }
    }

    private static List<(int Number, List<string> Cells)> Parse(string text)
    {
        var separator = DetectSeparator(text);
        var records = new List<(int, List<string>)>();
        var cells = new List<string>();
        var cell = new StringBuilder();
        var inQuotes = false;
        var number = 1;

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (inQuotes)
            {
                if (c == '"' && i + 1 < text.Length && text[i + 1] == '"')
                {
                    cell.Append('"');
                    i++;
                }
                else if (c == '"')
                {
                    inQuotes = false;
                }
                else
                {
                    cell.Append(c);
                }
            }
            else if (c == '"' && cell.Length == 0)
            {
                inQuotes = true;
            }
            else if (c == separator)
            {
                cells.Add(cell.ToString());
                cell.Clear();
            }
            else if (c is '\r' or '\n')
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                {
                    i++;
                }

                cells.Add(cell.ToString());
                cell.Clear();
                records.Add((number++, cells));
                cells = [];
            }
            else
            {
                cell.Append(c);
            }
        }

        if (cell.Length > 0 || cells.Count > 0)
        {
            cells.Add(cell.ToString());
            records.Add((number, cells));
        }

        return records;
    }

    /// <summary>The separator that occurs most often in the first line outside quotes; semicolon on a tie.</summary>
    private static char DetectSeparator(string text)
    {
        var counts = new Dictionary<char, int>();
        var inQuotes = false;
        foreach (var c in text)
        {
            if (c == '"')
            {
                inQuotes = !inQuotes;
            }
            else if (!inQuotes && c is '\r' or '\n')
            {
                break;
            }
            else if (!inQuotes && Separators.Contains(c))
            {
                counts[c] = counts.GetValueOrDefault(c) + 1;
            }
        }

        return Separators.OrderByDescending(s => counts.GetValueOrDefault(s)).First();
    }
}
