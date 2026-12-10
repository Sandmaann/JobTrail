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
    }

    public void ChangeKind(CompanyKind kind) => Kind = kind;

    public void UpdateDetails(CompanyDetails details)
    {
        Location = Guard.Optional(details.Location);
        Website = Guard.WebUrl(details.Website, "Website");
        Notes = Guard.Optional(details.Notes);
        Rating = Guard.Range(details.Rating, 1, 5, "Rating");
    }
}
