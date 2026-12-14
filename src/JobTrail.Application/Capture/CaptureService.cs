using JobTrail.Application.Activity;
using JobTrail.Application.Ai;
using JobTrail.Application.Persistence;
using JobTrail.Application.Postings;
using JobTrail.Domain.Activity;
using JobTrail.Domain.Applications;
using JobTrail.Domain.Common;
using JobTrail.Domain.Companies;
using JobTrail.Domain.Postings;
using Microsoft.EntityFrameworkCore;

namespace JobTrail.Application.Capture;

/// <summary>A link and/or pasted text to capture. With text, the link is only recorded, not loaded.</summary>
public sealed record CapturePreviewRequest(string? Url = null, string? Text = null);

/// <summary>The posting as it would be saved; the user can change every field before saving.</summary>
public sealed record CaptureDraft(
    string Company,
    string Title,
    string? Location,
    string? Remote,
    string? Salary,
    string? Description,
    ContactSuggestion? Contact,
    string? Source,
    string? Url);

public sealed record KnownCompany(Guid Id, string Name);

public sealed record KnownPosting(Guid Id, string Title, IReadOnlyList<Guid> ApplicationIds);

/// <summary>
/// Result of the preview. <c>AiUsed</c> is false when AI is off and the draft comes from the page's structured data.
/// <c>ExistingCompany</c> and <c>ExistingPosting</c> tell what is already known.
/// </summary>
public sealed record CapturePreview(
    CaptureDraft Draft,
    bool AiUsed,
    Guid? AiLogId,
    bool InputTruncated,
    KnownCompany? ExistingCompany,
    KnownPosting? ExistingPosting);

/// <summary>An application created together with the captured posting.</summary>
public sealed record CaptureApplicationInput(
    ApplicationStatus Status = ApplicationStatus.Preparing,
    DateOnly? AppliedOn = null,
    string? NextStep = null,
    DateOnly? NextStepDue = null,
    int? Interest = null);

/// <summary>
/// The reviewed posting to save. <c>CompanyId</c> picks an existing company, otherwise a company named
/// <c>CompanyName</c> is used or created. <c>ExistingPostingId</c> adds the sighting to a known posting.
/// <c>AiLogId</c> (from the preview) links the AI log entry to the saved posting.
/// </summary>
public sealed record CaptureRequest(
    string CompanyName,
    string Title,
    string? Location = null,
    string? Remote = null,
    string? Salary = null,
    string? Description = null,
    string? Source = null,
    string? Url = null,
    Guid? CompanyId = null,
    Guid? ExistingPostingId = null,
    CaptureApplicationInput? Application = null,
    Guid? AiLogId = null);

/// <summary>What is already known about a link: the posting with its company, or nothing.</summary>
public sealed record CaptureKnownResult(KnownCompany? Company, KnownPosting? Posting);

public sealed record CaptureResult(Guid CompanyId, bool CompanyCreated, Guid PostingId, bool PostingCreated, Guid? ApplicationId);

/// <summary>Capture of a posting: preview (load, extract, check what is known), then save.</summary>
public interface ICaptureService
{
    Task<CapturePreview> PreviewAsync(CapturePreviewRequest request, CancellationToken cancellationToken);

    /// <summary>Saves without AI. A known posting gets a new sighting instead of a duplicate.</summary>
    Task<CaptureResult> SaveAsync(CaptureRequest request, CancellationToken cancellationToken);

    /// <summary>The known posting for a link, without AI; used before the (slower) preview.</summary>
    Task<CaptureKnownResult> FindKnownAsync(string url, CancellationToken cancellationToken);
}

internal sealed class CaptureService(
    IJobTrailDbContext db,
    IAiClient ai,
    IPostingExtractor extractor,
    IPostingPageLoader pageLoader,
    TimeProvider time,
    ActivityScope activity) : ICaptureService
{
    public async Task<CapturePreview> PreviewAsync(CapturePreviewRequest request, CancellationToken cancellationToken)
    {
        PostingSource source;
        StructuredPosting? structured = null;
        if (!string.IsNullOrWhiteSpace(request.Text))
        {
            source = new PostingSource(request.Text, request.Url);
        }
        else if (!string.IsNullOrWhiteSpace(request.Url))
        {
            var page = await pageLoader.LoadAsync(request.Url, cancellationToken);
            source = page.ToSource();
            structured = page.Structured;
        }
        else
        {
            throw new DomainException(DomainErrorCodes.Required, "A link or the posting text is required.");
        }

        CaptureDraft draft;
        Guid? logId = null;
        var truncated = false;
        if (ai.GetStatus().Available)
        {
            var suggestion = await extractor.ExtractAsync(source, cancellationToken);
            draft = new CaptureDraft(
                suggestion.Company, suggestion.Title, suggestion.Location, suggestion.Remote, suggestion.Salary,
                suggestion.Description, suggestion.Contact, suggestion.Source, suggestion.Url);
            logId = suggestion.AiLogId;
            truncated = suggestion.InputTruncated;
        }
        else if (structured is { Company: { } company, Title: { } title })
        {
            draft = new CaptureDraft(company, title, structured.Location, structured.Remote, structured.Salary, structured.Description, null, null, source.Url);
        }
        else
        {
            throw new AiException(AiErrorCodes.Unavailable, "AI is off and the page has no structured posting data.");
        }

        var existingCompany = await FindCompanyAsync(draft.Company, cancellationToken);
        var existingPosting = await FindPostingAsync(existingCompany?.Id, draft.Title, draft.Url, cancellationToken);
        KnownPosting? knownPosting = null;
        if (existingPosting is not null)
        {
            knownPosting = await KnownAsync(existingPosting, cancellationToken);
            existingCompany ??= await db.Companies.IncludeArchived().FirstOrDefaultAsync(c => c.Id == existingPosting.CompanyId, cancellationToken);
        }

        return new CapturePreview(
            draft,
            logId is not null,
            logId,
            truncated,
            existingCompany is null ? null : new KnownCompany(existingCompany.Id, existingCompany.Name),
            knownPosting);
    }

    public async Task<CaptureKnownResult> FindKnownAsync(string url, CancellationToken cancellationToken)
    {
        if (PostingUrl.Normalize(url) is null)
        {
            throw new DomainException(DomainErrorCodes.InvalidUrl, "URL must be an http or https URL.");
        }

        if (await FindPostingByUrlAsync(url, null, cancellationToken) is not { } posting)
        {
            return new CaptureKnownResult(null, null);
        }

        var company = await db.Companies.IncludeArchived().Where(c => c.Id == posting.CompanyId)
            .Select(c => new KnownCompany(c.Id, c.Name)).FirstAsync(cancellationToken);
        return new CaptureKnownResult(company, await KnownAsync(posting, cancellationToken));
    }

    public async Task<CaptureResult> SaveAsync(CaptureRequest request, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var (company, companyCreated) = await ResolveCompanyAsync(request, cancellationToken);

        JobPosting? posting;
        if (request.ExistingPostingId is { } postingId)
        {
            posting = await db.JobPostings.IncludeArchived().FirstOrDefaultAsync(p => p.Id == postingId && p.CompanyId == company.Id, cancellationToken)
                ?? throw new DomainException(DomainErrorCodes.InvalidReference, "Job posting of this company not found.");
        }
        else
        {
            posting = companyCreated ? null : await FindPostingAsync(company.Id, request.Title, Clean(request.Url), cancellationToken);
        }

        var postingCreated = posting is null;
        if (posting is null)
        {
            posting = new JobPosting(company.Id, new JobPostingDetails(request.Title, request.Location, request.Remote, request.Salary, request.Description), now);
            db.JobPostings.Add(posting);
        }

        // Capturing a posting by hand means it is of interest, also when the worker had found it before.
        posting.ChangeStatus(PostingStatus.Interesting);
        posting.AddSighting(Clean(request.Source) ?? PostingMapping.ManualSource, request.Url, now);

        Guid? applicationId = null;
        if (request.Application is { } input)
        {
            var application = new JobApplication(
                company.Id, input.Status, now, new ApplicationDetails(posting.Id, Clean(request.Source), AppliedOn: input.AppliedOn));
            application.SetInterest(input.Interest);
            application.SetNextStep(input.NextStep, input.NextStepDue);
            db.Applications.Add(application);
            applicationId = application.Id;
        }

        if (request.AiLogId is { } logId
            && await db.AiCallLogs.FirstOrDefaultAsync(l => l.Id == logId, cancellationToken) is { } log)
        {
            log.RelateTo(nameof(JobPosting), posting.Id);
        }

        using (activity.Begin(ActivityAction.Captured))
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        return new CaptureResult(company.Id, companyCreated, posting.Id, postingCreated, applicationId);
    }

    private async Task<(Company Company, bool Created)> ResolveCompanyAsync(CaptureRequest request, CancellationToken cancellationToken)
    {
        if (request.CompanyId is { } companyId)
        {
            var existing = await db.Companies.IncludeArchived().FirstOrDefaultAsync(c => c.Id == companyId, cancellationToken)
                ?? throw new DomainException(DomainErrorCodes.InvalidReference, "Company not found.");
            return (existing, false);
        }

        if (await FindCompanyAsync(request.CompanyName, cancellationToken) is { } known)
        {
            return (known, false);
        }

        var company = new Company(request.CompanyName, CompanyKind.Employer);
        db.Companies.Add(company);
        return (company, true);
    }

    private async Task<Company?> FindCompanyAsync(string? name, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var normalized = CompanyName.Normalize(name);
        return await db.Companies.IncludeArchived()
            .Where(c => c.NormalizedName == normalized || c.Aliases.Contains(normalized))
            .OrderBy(c => c.NormalizedName != normalized)
            .ThenBy(c => c.ArchivedAt != null)
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>A posting is known when a sighting has the same link, or the company has a posting with the same title.</summary>
    private async Task<JobPosting?> FindPostingAsync(Guid? companyId, string? title, string? url, CancellationToken cancellationToken)
    {
        if (await FindPostingByUrlAsync(url, companyId, cancellationToken) is { } byUrl)
        {
            return byUrl;
        }

        if (companyId is null || string.IsNullOrWhiteSpace(title))
        {
            return null;
        }

        var postings = await db.JobPostings.IncludeArchived().Where(p => p.CompanyId == companyId).ToListAsync(cancellationToken);
        return postings.FirstOrDefault(p => string.Equals(p.Title.Trim(), title.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>A posting with a sighting of the same link (see <see cref="PostingUrl"/>), archived ones included.</summary>
    private async Task<JobPosting?> FindPostingByUrlAsync(string? url, Guid? companyId, CancellationToken cancellationToken)
    {
        // Narrow down in the database by scheme, host and path (LIKE ignores case); compare the normalized links in memory.
        if (PostingUrl.SearchPrefix(url) is not { } prefix)
        {
            return null;
        }

        var candidates = await db.JobPostings.IncludeArchived()
            // LIKE wildcards in the prefix (_ and %) only widen the candidates; the exact check follows.
            .Where(p => p.Sightings.Any(s => s.Url != null && EF.Functions.Like(s.Url, prefix + "%")))
            .Where(p => companyId == null || p.CompanyId == companyId)
            .ToListAsync(cancellationToken);
        return candidates.FirstOrDefault(p => p.Sightings.Any(s => PostingUrl.SameAs(s.Url, url)));
    }

    private async Task<KnownPosting> KnownAsync(JobPosting posting, CancellationToken cancellationToken)
    {
        var applicationIds = await db.Applications.IncludeArchived()
            .Where(a => a.JobPostingId == posting.Id).Select(a => a.Id).ToListAsync(cancellationToken);
        return new KnownPosting(posting.Id, posting.Title, applicationIds);
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
