using System.Text.Json;
using JobTrail.Application.Ai;
using JobTrail.Application.Common;
using JobTrail.Application.Persistence;
using JobTrail.Domain.Applications;
using JobTrail.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace JobTrail.Application.CoverLetters;

/// <summary>The cover letter of an application; null text and date while there is none.</summary>
public sealed record CoverLetterResponse(string? Text, DateTimeOffset? UpdatedAt);

/// <summary>Text of a cover letter edited by hand; empty removes it.</summary>
public sealed record CoverLetterInput(string? Text);

/// <summary>Optional instructions for one draft, e.g. "mention the move to Leipzig".</summary>
public sealed record CoverLetterDraftInput(string? Instructions);

/// <summary>Cover letters of applications: drafts by the AI, edited and stored by hand.</summary>
public interface ICoverLetterService
{
    /// <exception cref="NotFoundException">The application does not exist.</exception>
    Task<CoverLetterResponse> GetAsync(Guid applicationId, CancellationToken cancellationToken);

    /// <exception cref="NotFoundException">The application does not exist.</exception>
    Task<CoverLetterResponse> UpdateAsync(Guid applicationId, CoverLetterInput input, CancellationToken cancellationToken);

    /// <summary>Writes a new draft with the AI and stores it, replacing the current text.</summary>
    /// <exception cref="NotFoundException">The application does not exist.</exception>
    /// <exception cref="ConflictException">No CV is stored in the cover letter settings.</exception>
    /// <exception cref="AiException">AI is off, the call failed, or the answer was unusable.</exception>
    Task<CoverLetterResponse> DraftAsync(Guid applicationId, CoverLetterDraftInput input, CancellationToken cancellationToken);
}

internal sealed class CoverLetterService(IJobTrailDbContext db, IAiClient ai, TimeProvider time) : ICoverLetterService
{
    public const int MaxInstructionsLength = 2000;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<CoverLetterResponse> GetAsync(Guid applicationId, CancellationToken cancellationToken) =>
        ToResponse(await FindAsync(applicationId, cancellationToken));

    public async Task<CoverLetterResponse> UpdateAsync(Guid applicationId, CoverLetterInput input, CancellationToken cancellationToken)
    {
        var application = await FindAsync(applicationId, cancellationToken);
        application.SetCoverLetter(input.Text, time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(application);
    }

    public async Task<CoverLetterResponse> DraftAsync(
        Guid applicationId, CoverLetterDraftInput input, CancellationToken cancellationToken)
    {
        if (input.Instructions is { Length: > MaxInstructionsLength })
        {
            throw new DomainException(
                DomainErrorCodes.OutOfRange, $"Instructions must be at most {MaxInstructionsLength} characters.");
        }

        var application = await FindAsync(applicationId, cancellationToken);
        var profile = await db.CoverLetterProfiles.FirstOrDefaultAsync(cancellationToken);
        if (profile?.Cv is not { } cv)
        {
            throw new ConflictException(ConflictCodes.CoverLetterCvMissing, "Store a CV in the cover letter settings first.");
        }

        var searchProfile = await db.SearchProfiles.Select(p => p.Profile).FirstOrDefaultAsync(cancellationToken);
        var company = await db.Companies.IncludeArchived().FirstAsync(c => c.Id == application.CompanyId, cancellationToken);
        var posting = application.JobPostingId is { } postingId
            ? await db.JobPostings.IncludeArchived().FirstOrDefaultAsync(p => p.Id == postingId, cancellationToken)
            : null;

        var source = new CoverLetterSource(
            searchProfile,
            cv,
            profile.Guidance,
            profile.SampleLetter,
            company.Name,
            company.Location,
            company.Website,
            posting?.Title,
            posting?.Location,
            posting?.Description,
            string.IsNullOrWhiteSpace(input.Instructions) ? null : input.Instructions.Trim());
        var result = await ai.GenerateJsonAsync(
            new AiRequest(
                CoverLetterPrompt.Purpose,
                CoverLetterPrompt.Instructions,
                CoverLetterPrompt.BuildInput(source),
                CoverLetterPrompt.Schema,
                new AiRelatedEntity(nameof(JobApplication), application.Id)),
            cancellationToken);
        application.SetCoverLetter(Parse(result.Json), time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(application);
    }

    /// <summary>Reads the letter from the AI answer; a missing, empty or too long letter is an invalid response.</summary>
    internal static string Parse(JsonElement json)
    {
        string? letter;
        try
        {
            letter = json.Deserialize<Answer>(Json)?.Letter?.Trim();
        }
        catch (JsonException e)
        {
            throw new AiException(AiErrorCodes.InvalidResponse, "The AI answer does not match the expected structure.", e);
        }

        return letter switch
        {
            null or { Length: 0 } => throw new AiException(AiErrorCodes.InvalidResponse, "The AI answer has no letter."),
            { Length: > JobApplication.MaxCoverLetterLength } =>
                throw new AiException(AiErrorCodes.InvalidResponse, "The letter of the AI answer is too long."),
            _ => letter,
        };
    }

    private async Task<JobApplication> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Applications.IncludeArchived().FirstOrDefaultAsync(a => a.Id == id, cancellationToken)
        ?? throw new NotFoundException("Application");

    private static CoverLetterResponse ToResponse(JobApplication application) =>
        new(application.CoverLetter, application.CoverLetterUpdatedAt);

    private sealed record Answer(string? Letter);
}
