using System.Text.Json;
using JobTrail.Application.Ai;
using JobTrail.Application.Common;
using JobTrail.Application.Persistence;
using JobTrail.Application.Postings;
using JobTrail.Application.Research;
using JobTrail.Domain.Common;
using JobTrail.Domain.Postings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace JobTrail.Application.Salary;

/// <summary>Estimates the salary of a posting with the AI and web search, on request only.</summary>
public interface ISalaryEstimateService
{
    /// <summary>Estimates the salary of the posting and stores the result on it, replacing an earlier estimate.</summary>
    /// <exception cref="NotFoundException">The posting does not exist.</exception>
    /// <exception cref="AiException">AI is off, the call failed, or the answer was unusable.</exception>
    Task<JobPostingResponse> EstimateAsync(Guid postingId, CancellationToken cancellationToken);
}

internal sealed class SalaryEstimateService(
    IJobTrailDbContext db, IAiClient ai, IOptions<ResearchOptions> research, TimeProvider time) : ISalaryEstimateService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly ResearchOptions _research = research.Value;

    public async Task<JobPostingResponse> EstimateAsync(Guid postingId, CancellationToken cancellationToken)
    {
        var posting = await db.JobPostings.IncludeArchived().FirstOrDefaultAsync(p => p.Id == postingId, cancellationToken)
            ?? throw new NotFoundException("Job posting");
        var company = await db.Companies.IncludeArchived().Where(c => c.Id == posting.CompanyId).Select(c => c.Name)
            .FirstAsync(cancellationToken);
        var result = await ai.GenerateJsonAsync(
            new AiRequest(
                SalaryEstimatePrompt.Purpose,
                SalaryEstimatePrompt.Instructions,
                SalaryEstimatePrompt.BuildInput(posting, company),
                SalaryEstimatePrompt.Schema,
                new AiRelatedEntity(nameof(JobPosting), posting.Id),
                WebSearch: new AiWebSearch(_research.EffectiveBlockedDomains, _research.MaxSearches)),
            cancellationToken);
        posting.RecordSalaryEstimate(Parse(result.Json, _research, time.GetUtcNow()));
        await db.SaveChangesAsync(cancellationToken);
        return posting.ToResponse();
    }

    /// <summary>
    /// Reads the AI answer. A wrong structure or an impossible range is an invalid response. Sources that are no http(s)
    /// link or point to a blocked domain are dropped.
    /// </summary>
    internal static SalaryEstimate Parse(JsonElement json, ResearchOptions research, DateTimeOffset now)
    {
        Answer? answer;
        try
        {
            answer = json.Deserialize<Answer>(Json);
        }
        catch (JsonException e)
        {
            throw new AiException(AiErrorCodes.InvalidResponse, "The AI answer does not match the expected structure.", e);
        }

        if (answer is not { Min: { } min, Max: { } max })
        {
            throw new AiException(AiErrorCodes.InvalidResponse, "The AI answer has no salary range.");
        }

        var sources = (answer.Sources ?? [])
            .Select(s => Uri.TryCreate(s?.Trim(), UriKind.Absolute, out var url) ? url : null)
            .OfType<Uri>()
            .Where(url => url.Scheme is "http" or "https" && !research.IsBlocked(url))
            .Select(url => url.ToString())
            .ToList();
        try
        {
            return new SalaryEstimate(min, max, answer.Reasoning, sources, now);
        }
        catch (DomainException e)
        {
            throw new AiException(AiErrorCodes.InvalidResponse, $"The AI answer has an invalid salary range: {e.Message}", e);
        }
    }

    private sealed record Answer(int? Min, int? Max, string? Reasoning, IReadOnlyList<string?>? Sources);
}
