using JobTrail.Domain.Common;

namespace JobTrail.Domain.Companies;

public sealed record CompanyDetails(string? Location = null, string? Website = null, string? Notes = null, int? Rating = null);

public sealed class Company : ArchivableEntity
{
    public Company(string name, CompanyKind kind)
    {
        Kind = kind;
        Rename(name);
    }

    private Company()
    {
    }

    public string Name { get; private set; } = string.Empty;

    /// <summary>See <see cref="CompanyName.Normalize"/>; used to find existing companies.</summary>
    public string NormalizedName { get; private set; } = string.Empty;

    /// <summary>
    /// Normalized names of companies merged into this one; fetched postings with these names are matched to this company.
    /// </summary>
    public IReadOnlyList<string> Aliases { get; private set; } = [];

    public CompanyKind Kind { get; private set; }

    public string? Location { get; private set; }

    public string? Website { get; private set; }

    public string? Notes { get; private set; }

    /// <summary>Own rating of the company, 1 (poor) to 5 (great).</summary>
    public int? Rating { get; private set; }

    public CompanyDetails Details => new(Location, Website, Notes, Rating);

    public void Rename(string name)
    {
        Name = Guard.Required(name, "Company name");
        NormalizedName = CompanyName.Normalize(Name);
        Aliases = Aliases.Where(a => a != NormalizedName).ToList();
    }

    public void ChangeKind(CompanyKind kind) => Kind = kind;

    /// <summary>Adds normalized names under which this company is also found, e.g. of a company merged into it.</summary>
    public void AddAliases(IEnumerable<string> normalizedNames)
    {
        Aliases = Aliases
            .Concat(normalizedNames)
            .Where(n => n.Length > 0 && n != NormalizedName)
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    public void UpdateDetails(CompanyDetails details)
    {
        Location = Guard.Optional(details.Location);
        Website = Guard.WebUrl(details.Website, "Website");
        Notes = Guard.Optional(details.Notes);
        Rating = Guard.Range(details.Rating, 1, 5, "Rating");
    }
}
