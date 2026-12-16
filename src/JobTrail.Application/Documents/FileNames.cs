using System.Text;

namespace JobTrail.Application.Documents;

/// <summary>Turns names typed by the user into file and folder names that work on Windows, Linux and SMB shares.</summary>
public static class FileNames
{
    public const int MaxLength = 80;

    private static readonly HashSet<char> Invalid = ['<', '>', ':', '"', '/', '\\', '|', '?', '*'];

    private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    /// <summary>
    /// Replaces characters not allowed in file names with <c>_</c>, collapses white space, trims dots and spaces at the
    /// ends and cuts to <paramref name="maxLength"/>. Returns <paramref name="fallback"/> when nothing is left.
    /// </summary>
    public static string Sanitize(string? name, string fallback = "Dokument", int maxLength = MaxLength)
    {
        var builder = new StringBuilder();
        var lastWasSpace = false;
        foreach (var c in (name ?? string.Empty).Normalize(NormalizationForm.FormC))
        {
            if (char.IsWhiteSpace(c))
            {
                if (!lastWasSpace && builder.Length > 0)
                {
                    builder.Append(' ');
                }

                lastWasSpace = true;
                continue;
            }

            lastWasSpace = false;
            builder.Append(char.IsControl(c) || Invalid.Contains(c) ? '_' : c);
        }

        var result = Trim(builder.ToString());
        if (result.Length > maxLength)
        {
            result = Trim(result[..maxLength]);
        }

        if (result.Length == 0)
        {
            return fallback;
        }

        var stem = result.Split('.')[0];
        return Reserved.Contains(stem) ? "_" + result : result;
    }

    private static string Trim(string value) => value.Trim(' ', '.');
}
