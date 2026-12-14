using JobTrail.Domain.Common;

namespace JobTrail.Domain.Companies;

public sealed record ContactDetails(string Name, string? Role = null, string? Email = null, string? Phone = null, string? Notes = null);

/// <summary>A person at a company or agency.</summary>
public sealed class Contact : ArchivableEntity
{
    public Contact(Guid companyId, ContactDetails details)
    {
        CompanyId = companyId;
        UpdateDetails(details);
    }

    private Contact()
    {
    }

    public Guid CompanyId { get; private set; }

    /// <summary>Moves the contact to another company, e.g. when two companies are merged.</summary>
    public void MoveTo(Guid companyId) => CompanyId = companyId;

    public string Name { get; private set; } = string.Empty;

    /// <summary>Function, e.g. "Team lead" or "Recruiter".</summary>
    public string? Role { get; private set; }

    public string? Email { get; private set; }

    public string? Phone { get; private set; }

    public string? Notes { get; private set; }

    public ContactDetails Details => new(Name, Role, Email, Phone, Notes);

    public void UpdateDetails(ContactDetails details)
    {
        Name = Guard.Required(details.Name, "Contact name");
        Role = Guard.Optional(details.Role);
        Email = Guard.Optional(details.Email);
        Phone = Guard.Optional(details.Phone);
        Notes = Guard.Optional(details.Notes);
    }
}
