using JobTrail.Application.Companies;
using Microsoft.AspNetCore.Http.HttpResults;

namespace JobTrail.Api.Companies;

/// <summary>Companies (employers and agencies) and their contacts. Errors are mapped by <see cref="Errors.ServiceExceptionHandler"/>.</summary>
public static class CompanyEndpoints
{
    public static IEndpointRouteBuilder MapCompanyEndpoints(this IEndpointRouteBuilder app)
    {
        var companies = app.MapGroup("/api/companies").WithTags("Companies")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);
        companies.MapGet("/", ListCompaniesAsync).WithName("ListCompanies");
        companies.MapGet("/{id:guid}", GetCompanyAsync).WithName("GetCompany");
        companies.MapPost("/", CreateCompanyAsync).WithName("CreateCompany");
        companies.MapPut("/{id:guid}", UpdateCompanyAsync).WithName("UpdateCompany");
        companies.MapPost("/{id:guid}/archive", ArchiveCompanyAsync).WithName("ArchiveCompany");
        companies.MapPost("/{id:guid}/restore", RestoreCompanyAsync).WithName("RestoreCompany");
        companies.MapDelete("/{id:guid}", DeleteCompanyAsync).WithName("DeleteCompany").ProducesProblem(StatusCodes.Status409Conflict);
        companies.MapPost("/{id:guid}/merge", MergeCompanyAsync).WithName("MergeCompany");
        companies.MapPost("/{id:guid}/contacts", AddContactAsync).WithName("AddContact");

        var contacts = app.MapGroup("/api/contacts").WithTags("Companies")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);
        contacts.MapPut("/{id:guid}", UpdateContactAsync).WithName("UpdateContact");
        contacts.MapPost("/{id:guid}/archive", ArchiveContactAsync).WithName("ArchiveContact");
        contacts.MapPost("/{id:guid}/restore", RestoreContactAsync).WithName("RestoreContact");
        contacts.MapDelete("/{id:guid}", DeleteContactAsync).WithName("DeleteContact");

        return app;
    }

    internal static async Task<Ok<CompanyResponse>> MergeCompanyAsync(
        Guid id, MergeCompaniesInput input, ICompanyService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.MergeAsync(id, input, cancellationToken));

    internal static async Task<Ok<IReadOnlyList<CompanySummary>>> ListCompaniesAsync(
        ICompanyService service, CancellationToken cancellationToken, bool includeArchived = false, string? search = null) =>
        TypedResults.Ok(await service.ListAsync(new CompanyQuery(includeArchived, search), cancellationToken));

    internal static async Task<Ok<CompanyResponse>> GetCompanyAsync(Guid id, ICompanyService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.GetAsync(id, cancellationToken));

    internal static async Task<Created<CompanyResponse>> CreateCompanyAsync(CompanyInput input, ICompanyService service, CancellationToken cancellationToken)
    {
        var company = await service.CreateAsync(input, cancellationToken);
        return TypedResults.Created($"/api/companies/{company.Id}", company);
    }

    internal static async Task<Ok<CompanyResponse>> UpdateCompanyAsync(Guid id, CompanyInput input, ICompanyService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.UpdateAsync(id, input, cancellationToken));

    internal static async Task<NoContent> ArchiveCompanyAsync(Guid id, ICompanyService service, CancellationToken cancellationToken)
    {
        await service.ArchiveAsync(id, cancellationToken);
        return TypedResults.NoContent();
    }

    internal static async Task<NoContent> RestoreCompanyAsync(Guid id, ICompanyService service, CancellationToken cancellationToken)
    {
        await service.RestoreAsync(id, cancellationToken);
        return TypedResults.NoContent();
    }

    internal static async Task<NoContent> DeleteCompanyAsync(Guid id, ICompanyService service, CancellationToken cancellationToken)
    {
        await service.DeleteAsync(id, cancellationToken);
        return TypedResults.NoContent();
    }

    internal static async Task<Created<ContactResponse>> AddContactAsync(Guid id, ContactInput input, ICompanyService service, CancellationToken cancellationToken)
    {
        var contact = await service.AddContactAsync(id, input, cancellationToken);
        return TypedResults.Created($"/api/contacts/{contact.Id}", contact);
    }

    internal static async Task<Ok<ContactResponse>> UpdateContactAsync(Guid id, ContactInput input, ICompanyService service, CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.UpdateContactAsync(id, input, cancellationToken));

    internal static async Task<NoContent> ArchiveContactAsync(Guid id, ICompanyService service, CancellationToken cancellationToken)
    {
        await service.ArchiveContactAsync(id, cancellationToken);
        return TypedResults.NoContent();
    }

    internal static async Task<NoContent> RestoreContactAsync(Guid id, ICompanyService service, CancellationToken cancellationToken)
    {
        await service.RestoreContactAsync(id, cancellationToken);
        return TypedResults.NoContent();
    }

    internal static async Task<NoContent> DeleteContactAsync(Guid id, ICompanyService service, CancellationToken cancellationToken)
    {
        await service.DeleteContactAsync(id, cancellationToken);
        return TypedResults.NoContent();
    }
}
