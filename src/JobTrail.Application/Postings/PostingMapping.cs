using JobTrail.Domain.Postings;

namespace JobTrail.Application.Postings;

internal static class PostingMapping
{
    /// <summary>Source of sightings entered by hand.</summary>
    public const string ManualSource = "Manual";

    public static JobPostingResponse ToResponse(this JobPosting posting) => new(
        posting.Id,
        posting.CompanyId,
        posting.Title,
        posting.Location,
        posting.Remote,
        posting.Salary,
        posting.Description,
        posting.CreatedAt,
        posting.ArchivedAt,
        posting.Status,
        posting is { Score: { } score, ScoredAt: { } scoredAt }
            ? new PostingScore(score, posting.ScoreReasoning, posting.ScoreGaps, scoredAt)
            : null,
        posting.Filter,
        posting.ToData(),
        posting.SalaryEstimate is { } estimate
            ? new PostingSalaryEstimate(estimate.Min, estimate.Max, estimate.Reasoning, estimate.Sources, estimate.EstimatedAt)
            : null,
        posting.Sightings.OrderBy(s => s.SeenAt).Select(s => new SightingResponse(s.Id, s.Source, s.Url, s.SeenAt)).ToList());

    public static PostingData ToData(this JobPosting posting) => new(posting.DataState, posting.DataNote, posting.ResearchedAt);

    public static JobPostingDetails ToDetails(this JobPostingInput input) =>
        new(input.Title, input.Location, input.Remote, input.Salary, input.Description);
}
