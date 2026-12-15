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
/// </summary>
public sealed class JobPosting : ArchivableEntity
{
    private readonly List<Sighting> _sightings = [];

    public JobPosting(
        Guid companyId, JobPostingDetails details, DateTimeOffset createdAt, PostingStatus status = PostingStatus.Interesting)
    {
        CompanyId = companyId;
        CreatedAt = createdAt;
        UpdateDetails(details);
        ChangeStatus(status);
    }

    private JobPosting()
    {
    }

    public Guid CompanyId { get; private set; }

    /// <summary>Assigns the posting to another company; its applications have to move along.</summary>
    public void MoveTo(Guid companyId) => CompanyId = companyId;

    public string Title { get; private set; } = string.Empty;

    public string? Location { get; private set; }

    /// <summary>Free text as advertised, e.g. "100 %" or "hybrid, 3 days in the office".</summary>
    public string? Remote { get; private set; }

    /// <summary>Free text as advertised, e.g. "60–70k".</summary>
    public string? Salary { get; private set; }

    /// <summary>Full text of the posting, kept because postings disappear online.</summary>
    public string? Description { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public PostingStatus Status { get; private set; }

    /// <summary>How well the posting fits the search profile, 0–100; null until scored.</summary>
    public int? Score { get; private set; }

    public string? ScoreReasoning { get; private set; }

    /// <summary>What the posting asks for that the profile does not offer.</summary>
    public string? ScoreGaps { get; private set; }

    public DateTimeOffset? ScoredAt { get; private set; }

    /// <summary>Set when the worker's filters dismissed the posting; cleared when the status changes.</summary>
    public FilterReason? FilterReason { get; private set; }

    public string? FilterDetail { get; private set; }

    /// <summary>How complete the information is; see <see cref="PostingDataState"/>.</summary>
    public PostingDataState DataState { get; private set; }

    /// <summary>Short explanation of the research result, e.g. what does not fit together.</summary>
    public string? DataNote { get; private set; }

    public DateTimeOffset? ResearchedAt { get; private set; }

    /// <summary>Lower end of the AI salary estimate (yearly gross, EUR); null until estimated.</summary>
    public int? EstimatedSalaryMin { get; private set; }

    public int? EstimatedSalaryMax { get; private set; }

    public string? SalaryEstimateReasoning { get; private set; }

    public IReadOnlyList<string> SalaryEstimateSources { get; private set; } = [];

    public DateTimeOffset? SalaryEstimatedAt { get; private set; }

    /// <summary>The latest AI salary estimate; null until estimated.</summary>
    public SalaryEstimate? SalaryEstimate =>
        this is { EstimatedSalaryMin: { } min, EstimatedSalaryMax: { } max, SalaryEstimatedAt: { } at }
            ? new SalaryEstimate(min, max, SalaryEstimateReasoning, SalaryEstimateSources, at)
            : null;

    public PostingFilter? Filter => FilterReason is { } reason ? new PostingFilter(reason, FilterDetail) : null;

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

    public void ChangeStatus(PostingStatus status)
    {
        if (!Enum.IsDefined(status))
        {
            throw new DomainException(DomainErrorCodes.OutOfRange, "Status is not valid.");
        }

        Status = status;
        FilterReason = null;
        FilterDetail = null;
    }

    /// <summary>Dismisses the posting because of a filter of the search profile.</summary>
    public void DismissByFilter(PostingFilter filter)
    {
        ChangeStatus(PostingStatus.Dismissed);
        FilterReason = filter.Reason;
        FilterDetail = Guard.Optional(filter.Detail);
    }

    public void SetScore(int score, string? reasoning, string? gaps, DateTimeOffset scoredAt)
    {
        Score = Guard.Range(score, 0, 100, "Score");
        ScoreReasoning = Guard.Optional(reasoning);
        ScoreGaps = Guard.Optional(gaps);
        ScoredAt = scoredAt;
    }

    /// <summary>Marks a posting whose source delivered only part of it, so the web research picks it up.</summary>
    public void MarkForResearch()
    {
        DataState = PostingDataState.Pending;
        DataNote = null;
        ResearchedAt = null;
    }

    /// <summary>
    /// Records the result of a web research. The score of a new posting is cleared, so it is scored again with the new
    /// information; postings already sorted by hand keep theirs, because only new postings are scored.
    /// </summary>
    public void RecordResearch(PostingDataState state, string? note, DateTimeOffset researchedAt)
    {
        if (state is PostingDataState.NotRequired or PostingDataState.Pending || !Enum.IsDefined(state))
        {
            throw new DomainException(DomainErrorCodes.OutOfRange, "A research ends as found, not found or contradictory.");
        }

        DataState = state;
        DataNote = Guard.Optional(note);
        ResearchedAt = researchedAt;
        if (Status == PostingStatus.New)
        {
            Score = null;
            ScoreReasoning = null;
            ScoreGaps = null;
            ScoredAt = null;
        }
    }

    /// <summary>Replaces the salary estimate. The advertised <see cref="Salary"/> stays as it is.</summary>
    public void RecordSalaryEstimate(SalaryEstimate estimate)
    {
        ArgumentNullException.ThrowIfNull(estimate);
        EstimatedSalaryMin = estimate.Min;
        EstimatedSalaryMax = estimate.Max;
        SalaryEstimateReasoning = estimate.Reasoning;
        SalaryEstimateSources = estimate.Sources;
        SalaryEstimatedAt = estimate.EstimatedAt;
    }

    public Sighting AddSighting(
        string source, string? url, DateTimeOffset seenAt, string? rawData = null, string? externalId = null)
    {
        var sighting = new Sighting(Id, source, url, seenAt, rawData, externalId);
        _sightings.Add(sighting);
        return sighting;
    }
}
