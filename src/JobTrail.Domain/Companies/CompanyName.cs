using System.Text.RegularExpressions;

namespace JobTrail.Domain.Companies;

/// <summary>Normalizes company names so the same company is recognized across sources and imports.</summary>
public static partial class CompanyName
{
    /// <summary>Lower case, single spaces, trailing legal form removed ("Example Software GmbH" → "example software").</summary>
    public static string Normalize(string name)
    {
        var normalized = Whitespace().Replace(name.Trim(), " ").ToLowerInvariant();
        var withoutLegalForm = TrailingLegalForm().Replace(normalized, string.Empty).Trim();
        return withoutLegalForm.Length > 0 ? withoutLegalForm : normalized;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    [GeneratedRegex(@"[\s,]+(gmbh\s*&\s*co\.?\s*kgaa|gmbh\s*&\s*co\.?\s*kg|ag\s*&\s*co\.?\s*kg|ggmbh|gmbh|mbh|ag|se|kgaa|kg|ohg|gbr|ug(\s*\(haftungsbeschränkt\))?|e\.\s?v\.|inc\.?|ltd\.?|llc|plc|corp\.?|b\.v\.|s\.a\.|s\.r\.l\.)$")]
    private static partial Regex TrailingLegalForm();
}
