using JobTrail.Domain.Tokens;

namespace JobTrail.Api.Mcp;

/// <summary>The MCP tool name of each <see cref="McpFunction"/>; the only place that links the two.</summary>
public static class McpToolNames
{
    public const string SearchPostings = "search_postings";
    public const string GetPosting = "get_posting";
    public const string ListInbox = "list_inbox";
    public const string SearchCompanies = "search_companies";
    public const string GetCompany = "get_company";
    public const string ListApplications = "list_applications";
    public const string GetApplication = "get_application";
    public const string GetSearchProfile = "get_search_profile";
    public const string AddHistoryEntry = "add_history_entry";
    public const string ChangeApplicationStatus = "change_application_status";
    public const string ChangePostingStatus = "change_posting_status";
    public const string CapturePosting = "capture_posting";

    public static IReadOnlyDictionary<string, McpFunction> Functions { get; } = new Dictionary<string, McpFunction>
    {
        [SearchPostings] = McpFunction.SearchPostings,
        [GetPosting] = McpFunction.GetPosting,
        [ListInbox] = McpFunction.ListInbox,
        [SearchCompanies] = McpFunction.SearchCompanies,
        [GetCompany] = McpFunction.GetCompany,
        [ListApplications] = McpFunction.ListApplications,
        [GetApplication] = McpFunction.GetApplication,
        [GetSearchProfile] = McpFunction.GetSearchProfile,
        [AddHistoryEntry] = McpFunction.AddHistoryEntry,
        [ChangeApplicationStatus] = McpFunction.ChangeApplicationStatus,
        [ChangePostingStatus] = McpFunction.ChangePostingStatus,
        [CapturePosting] = McpFunction.CapturePosting,
    };
}
