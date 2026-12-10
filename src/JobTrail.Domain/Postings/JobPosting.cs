using JobTrail.Domain.Common;

namespace JobTrail.Domain.Postings;

public sealed record JobPostingDetails(
    string Title,
    string? Location = null,
    string? Remote = null,
    string? Salary = null,
    string? Description = null);

/// <summary>
/// An advertised job. The same posting found on several sources is one posting with several <see cref="Sighting"/>s.
/// Matching, score and inbox status follow in a later step.
/// </summary>
public sealed class JobPosting : ArchivableEntity
{
    private readonly List<Sighting> _sightings = [];

    public JobPosting(Guid companyId, JobPostingDetails details, DateTimeOffset createdAt)
    {
        CompanyId = companyId;
        CreatedAt = createdAt;
        UpdateDetails(details);
    }

    private JobPosting()
    {
    }

    public Guid CompanyId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string? Location { get; private set; }

    /// <summary>Free text as advertised, e.g. "100 %" or "hybrid, 3 days in the office".</summary>
    public string? Remote { get; private set; }

    /// <summary>Free text as advertised, e.g. "60–70k".</summary>
    public string? Salary { get; private set; }

    /// <summary>Full text of the posting, kept because postings disappear online.</summary>
    public string? Description { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public IReadOnlyList<Sighting> Sightings => _sightings;

    public JobPostingDetails Details => new(Title, Location, Remote, Salary, Description);

    public void UpdateDetails(JobPostingDetails details)
    {
        Title = Guard.Required(details.Title, "Title");
        Location = Guard.Optional(details.Location);
        Remote = Guard.Optional(details.Remote);
        Salary = Guard.Optional(details.Salary);
        Description = Guard.Optional(details.Description);
    }

    public Sighting AddSighting(string source, string? url, DateTimeOffset seenAt, string? rawData = null)
    {
        var sighting = new Sighting(Id, source, url, seenAt, rawData);
        _sightings.Add(sighting);
        return sighting;
    }
}
