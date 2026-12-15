namespace JobTrail.Domain.Tokens;

/// <summary>A function of the MCP server. Each one is allowed per API token; none is allowed by default.</summary>
public enum McpFunction
{
    SearchPostings,
    GetPosting,
    ListInbox,
    SearchCompanies,
    GetCompany,
    ListApplications,
    GetApplication,
    GetSearchProfile,
    AddHistoryEntry,
    ChangeApplicationStatus,
    ChangePostingStatus,
    CapturePosting,
}

/// <summary>Whether an MCP function only reads data or also changes it.</summary>
public enum McpFunctionKind
{
    Read,
    Write,
}

public static class McpFunctionCatalog
{
    private static readonly HashSet<McpFunction> Writing =
    [
        McpFunction.AddHistoryEntry,
        McpFunction.ChangeApplicationStatus,
        McpFunction.ChangePostingStatus,
        McpFunction.CapturePosting,
    ];

    /// <summary>All functions in display order.</summary>
    public static IReadOnlyList<McpFunction> All { get; } = Enum.GetValues<McpFunction>();

    public static McpFunctionKind KindOf(McpFunction function) =>
        Writing.Contains(function) ? McpFunctionKind.Write : McpFunctionKind.Read;
}
