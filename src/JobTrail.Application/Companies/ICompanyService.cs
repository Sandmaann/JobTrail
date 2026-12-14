namespace JobTrail.Application.Companies;

/// <summary>Companies (employers and agencies) and their contacts.</summary>
public interface ICompanyService
{
    Task<IReadOnlyList<CompanySummary>> ListAsync(CompanyQuery query, CancellationToken cancellationToken);

    /// <summary>Returns the company with all its contacts, archived ones included; works for archived companies too.</summary>
    Task<CompanyResponse> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<CompanyResponse> CreateAsync(CompanyInput input, CancellationToken cancellationToken);

    Task<CompanyResponse> UpdateAsync(Guid id, CompanyInput input, CancellationToken cancellationToken);

    Task ArchiveAsync(Guid id, CancellationToken cancellationToken);

    Task RestoreAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Deletes a wrongly created company. Fails with <see cref="Common.ConflictCodes.CompanyInUse"/> if anything refers to it.</summary>
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Merges another company into this one; see <see cref="MergeCompaniesInput"/>.</summary>
    Task<CompanyResponse> MergeAsync(Guid targetId, MergeCompaniesInput input, CancellationToken cancellationToken);

    Task<ContactResponse> AddContactAsync(Guid companyId, ContactInput input, CancellationToken cancellationToken);

    Task<ContactResponse> UpdateContactAsync(Guid contactId, ContactInput input, CancellationToken cancellationToken);

    Task ArchiveContactAsync(Guid contactId, CancellationToken cancellationToken);

    Task RestoreContactAsync(Guid contactId, CancellationToken cancellationToken);

    /// <summary>Deletes a wrongly created contact; references from applications and history are cleared.</summary>
    Task DeleteContactAsync(Guid contactId, CancellationToken cancellationToken);
}
