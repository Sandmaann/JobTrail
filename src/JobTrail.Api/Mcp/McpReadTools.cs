using System.ComponentModel;
using JobTrail.Application.Applications;
using JobTrail.Application.Companies;
using JobTrail.Application.Postings;
using JobTrail.Application.Search;
using JobTrail.Domain.Applications;
using JobTrail.Domain.Postings;
using ModelContextProtocol.Server;

namespace JobTrail.Api.Mcp;

/// <summary>Reading MCP tools. Results are kept compact: lists are paged and long texts are cut.</summary>
[McpServerToolType]
public sealed class McpReadTools
{
    public const int DefaultLimit = 20;
    public const int MaxLimit = 50;

    /// <summary>Longest posting text returned; longer texts are cut and marked.</summary>
    public const int MaxTextLength = 8000;

    [McpServerTool(Name = McpToolNames.SearchPostings, ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Searches job postings by words in title, company, place and text, newest first. Without words it lists all postings.")]
    public static Task<Page<PostingSearchHit>> SearchPostingsAsync(
        IPostingSearchService search,
        [Description("Words that must all occur, e.g. \"backend leipzig\". Empty for all postings.")] string? query = null,
        [Description("Only postings with this status: New (inbox), Interesting (saved), Dismissed.")] PostingStatus? status = null,
        [Description("Also archived postings.")] bool includeArchived = false,
        [Description("Number of results to skip, for paging.")] int offset = 0,
        [Description("Maximum number of results, 1 to 50.")] int limit = DefaultLimit,
        CancellationToken cancellationToken = default) =>
        search.SearchAsync(new PostingSearchQuery(query, status, includeArchived, offset, Clamp(limit)), cancellationToken);

    [McpServerTool(Name = McpToolNames.GetPosting, ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Reads one job posting with its full text, score, salary estimate and the places it was found.")]
    public static async Task<JobPostingResponse> GetPostingAsync(
        IJobPostingService postings,
        [Description("Id of the posting.")] Guid id,
        CancellationToken cancellationToken = default)
    {
        return Compact(await postings.GetAsync(id, cancellationToken));
    }

    [McpServerTool(Name = McpToolNames.ListInbox, ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Lists new postings from the job sources that are not sorted yet, best score first.")]
    public static async Task<Page<InboxPosting>> ListInboxAsync(
        IJobPostingService postings,
        [Description("Number of results to skip, for paging.")] int offset = 0,
        [Description("Maximum number of results, 1 to 50.")] int limit = DefaultLimit,
        CancellationToken cancellationToken = default) =>
        Paged(await postings.ListInboxAsync(false, null, cancellationToken), offset, limit);

    [McpServerTool(Name = McpToolNames.SearchCompanies, ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Searches companies by name, alphabetically. Without a name it lists all companies.")]
    public static async Task<Page<CompanySummary>> SearchCompaniesAsync(
        ICompanyService companies,
        [Description("Part of the company name.")] string? name = null,
        [Description("Also archived companies.")] bool includeArchived = false,
        [Description("Number of results to skip, for paging.")] int offset = 0,
        [Description("Maximum number of results, 1 to 50.")] int limit = DefaultLimit,
        CancellationToken cancellationToken = default) =>
        Paged(await companies.ListAsync(new CompanyQuery(includeArchived, name), cancellationToken), offset, limit);

    [McpServerTool(Name = McpToolNames.GetCompany, ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Reads one company with its contacts, postings and applications.")]
    public static async Task<McpCompany> GetCompanyAsync(
        ICompanyService companies,
        IJobPostingService postings,
        IJobApplicationService applications,
        [Description("Id of the company.")] Guid id,
        CancellationToken cancellationToken = default)
    {
        var company = await companies.GetAsync(id, cancellationToken);
        return new McpCompany(
            company with { Notes = Cut(company.Notes) },
            await postings.ListAsync(id, true, cancellationToken),
            await applications.ListAsync(new ApplicationQuery(IncludeArchived: true, CompanyId: id), cancellationToken));
    }

    [McpServerTool(Name = McpToolNames.ListApplications, ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Lists applications with status, dates and next step.")]
    public static async Task<Page<ApplicationSummary>> ListApplicationsAsync(
        IJobApplicationService applications,
        [Description("Only applications with this status: Preparing, Applied, Interview (first interview), TechnicalInterview, FurtherInterview (any later round), Offer, Rejected, Withdrawn.")] ApplicationStatus? status = null,
        [Description("Also archived applications.")] bool includeArchived = false,
        [Description("Number of results to skip, for paging.")] int offset = 0,
        [Description("Maximum number of results, 1 to 50.")] int limit = DefaultLimit,
        CancellationToken cancellationToken = default) =>
        Paged(await applications.ListAsync(new ApplicationQuery(status, includeArchived), cancellationToken), offset, limit);

    [McpServerTool(Name = McpToolNames.GetApplication, ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Reads one application with its posting and the full history (mails, calls, interviews, next steps).")]
    public static async Task<ApplicationResponse> GetApplicationAsync(
        IJobApplicationService applications,
        [Description("Id of the application.")] Guid id,
        CancellationToken cancellationToken = default)
    {
        return Compact(await applications.GetAsync(id, cancellationToken));
    }

    [McpServerTool(Name = McpToolNames.GetSearchProfile, ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Reads the search profile: search terms, place and radius, filter words and the profile text about what the user wants.")]
    public static Task<SearchProfileDto> GetSearchProfileAsync(
        ISearchProfileService profile, CancellationToken cancellationToken = default) =>
        profile.GetAsync(cancellationToken);

    internal static JobPostingResponse Compact(JobPostingResponse posting) =>
        posting with { Description = Cut(posting.Description) };

    internal static ApplicationResponse Compact(ApplicationResponse application) =>
        application with { Notes = Cut(application.Notes), Posting = application.Posting is { } p ? Compact(p) : null };

    internal static string? Cut(string? text) =>
        text is { Length: > MaxTextLength } ? string.Concat(text.AsSpan(0, MaxTextLength), " […gekürzt]") : text;

    private static int Clamp(int limit) => Math.Clamp(limit, 1, MaxLimit);

    private static Page<T> Paged<T>(IReadOnlyList<T> all, int offset, int limit)
    {
        var skip = Math.Max(0, offset);
        return new Page<T>([.. all.Skip(skip).Take(Clamp(limit))], all.Count, skip);
    }
}

/// <summary>A company with its postings and applications, archived ones included.</summary>
public sealed record McpCompany(
    CompanyResponse Company, IReadOnlyList<JobPostingSummary> Postings, IReadOnlyList<ApplicationSummary> Applications);
