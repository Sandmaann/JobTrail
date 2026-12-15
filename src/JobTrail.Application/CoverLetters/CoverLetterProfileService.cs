using JobTrail.Application.Persistence;
using JobTrail.Domain.CoverLetters;
using Microsoft.EntityFrameworkCore;

namespace JobTrail.Application.CoverLetters;

/// <summary>CV, guidance and sample letter for cover letters; each null when empty.</summary>
public sealed record CoverLetterProfileDto(string? Cv, string? Guidance, string? SampleLetter);

/// <summary>The one cover letter profile. Until it is saved for the first time, it is empty.</summary>
public interface ICoverLetterProfileService
{
    Task<CoverLetterProfileDto> GetAsync(CancellationToken cancellationToken);

    Task<CoverLetterProfileDto> UpdateAsync(CoverLetterProfileDto input, CancellationToken cancellationToken);
}

internal sealed class CoverLetterProfileService(IJobTrailDbContext db) : ICoverLetterProfileService
{
    public async Task<CoverLetterProfileDto> GetAsync(CancellationToken cancellationToken) =>
        await db.CoverLetterProfiles.FirstOrDefaultAsync(cancellationToken) is { } profile
            ? ToDto(profile)
            : new CoverLetterProfileDto(null, null, null);

    public async Task<CoverLetterProfileDto> UpdateAsync(CoverLetterProfileDto input, CancellationToken cancellationToken)
    {
        var details = new CoverLetterProfileDetails(input.Cv, input.Guidance, input.SampleLetter);
        var profile = await db.CoverLetterProfiles.FirstOrDefaultAsync(cancellationToken);
        if (profile is null)
        {
            profile = new CoverLetterProfile(details);
            db.CoverLetterProfiles.Add(profile);
        }
        else
        {
            profile.Update(details);
        }

        await db.SaveChangesAsync(cancellationToken);
        return ToDto(profile);
    }

    private static CoverLetterProfileDto ToDto(CoverLetterProfile p) => new(p.Cv, p.Guidance, p.SampleLetter);
}
