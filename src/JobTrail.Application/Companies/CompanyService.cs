using JobTrail.Application.Common;
using JobTrail.Application.Persistence;
using JobTrail.Domain.Companies;
using Microsoft.EntityFrameworkCore;

namespace JobTrail.Application.Companies;

internal sealed class CompanyService(IJobTrailDbContext db, TimeProvider time) : ICompanyService
{
    public async Task<IReadOnlyList<CompanySummary>> ListAsync(CompanyQuery query, CancellationToken cancellationToken)
    {
        var companies = db.Companies.IncludeArchived(query.IncludeArchived);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim().ToLowerInvariant();
            companies = companies.Where(c => c.NormalizedName.Contains(search));
        }

        return await companies
            .OrderBy(c => c.NormalizedName)
            .Select(c => new CompanySummary(
                c.Id,
                c.Name,
                c.Kind,
                c.Location,
                c.Rating,
                // Explicit, because including archived companies switches the archive filter off for the whole query.
                db.Applications.Count(a => a.CompanyId == c.Id && a.ArchivedAt == null),
                c.ArchivedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<CompanyResponse> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var company = await FindCompanyAsync(id, cancellationToken);
        var contacts = await db.Contacts.IncludeArchived()
            .Where(c => c.CompanyId == id)
            .OrderBy(c => c.Name)
            .ToListAsync(cancellationToken);
        return ToResponse(company, contacts);
    }

    public async Task<CompanyResponse> CreateAsync(CompanyInput input, CancellationToken cancellationToken)
    {
        var company = new Company(input.Name, input.Kind);
        company.UpdateDetails(ToDetails(input));
        db.Companies.Add(company);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(company, []);
    }

    public async Task<CompanyResponse> UpdateAsync(Guid id, CompanyInput input, CancellationToken cancellationToken)
    {
        var company = await FindCompanyAsync(id, cancellationToken);
        company.Rename(input.Name);
        company.ChangeKind(input.Kind);
        company.UpdateDetails(ToDetails(input));
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task ArchiveAsync(Guid id, CancellationToken cancellationToken)
    {
        (await FindCompanyAsync(id, cancellationToken)).Archive(time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task RestoreAsync(Guid id, CancellationToken cancellationToken)
    {
        (await FindCompanyAsync(id, cancellationToken)).Restore();
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var company = await FindCompanyAsync(id, cancellationToken);
        var inUse =
            await db.Contacts.IncludeArchived().AnyAsync(c => c.CompanyId == id, cancellationToken)
            || await db.JobPostings.IncludeArchived().AnyAsync(p => p.CompanyId == id, cancellationToken)
            || await db.Applications.IncludeArchived().AnyAsync(a => a.CompanyId == id, cancellationToken);
        if (inUse)
        {
            throw new ConflictException(
                ConflictCodes.CompanyInUse,
                "The company still has contacts, postings or applications. Archive it instead.");
        }

        db.Companies.Remove(company);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<ContactResponse> AddContactAsync(Guid companyId, ContactInput input, CancellationToken cancellationToken)
    {
        await FindCompanyAsync(companyId, cancellationToken);
        var contact = new Contact(companyId, ToDetails(input));
        db.Contacts.Add(contact);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(contact);
    }

    public async Task<ContactResponse> UpdateContactAsync(Guid contactId, ContactInput input, CancellationToken cancellationToken)
    {
        var contact = await FindContactAsync(contactId, cancellationToken);
        contact.UpdateDetails(ToDetails(input));
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(contact);
    }

    public async Task ArchiveContactAsync(Guid contactId, CancellationToken cancellationToken)
    {
        (await FindContactAsync(contactId, cancellationToken)).Archive(time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task RestoreContactAsync(Guid contactId, CancellationToken cancellationToken)
    {
        (await FindContactAsync(contactId, cancellationToken)).Restore();
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteContactAsync(Guid contactId, CancellationToken cancellationToken)
    {
        db.Contacts.Remove(await FindContactAsync(contactId, cancellationToken));
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<Company> FindCompanyAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Companies.IncludeArchived().FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
        ?? throw new NotFoundException("Company");

    private async Task<Contact> FindContactAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Contacts.IncludeArchived().FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
        ?? throw new NotFoundException("Contact");

    private static CompanyDetails ToDetails(CompanyInput input) => new(input.Location, input.Website, input.Notes, input.Rating);

    private static ContactDetails ToDetails(ContactInput input) => new(input.Name, input.Role, input.Email, input.Phone, input.Notes);

    private static CompanyResponse ToResponse(Company company, IEnumerable<Contact> contacts) => new(
        company.Id,
        company.Name,
        company.Kind,
        company.Location,
        company.Website,
        company.Notes,
        company.Rating,
        company.ArchivedAt,
        contacts.Select(ToResponse).ToList());

    private static ContactResponse ToResponse(Contact contact) => new(
        contact.Id,
        contact.CompanyId,
        contact.Name,
        contact.Role,
        contact.Email,
        contact.Phone,
        contact.Notes,
        contact.ArchivedAt);
}
