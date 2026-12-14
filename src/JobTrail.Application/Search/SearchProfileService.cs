using JobTrail.Application.Persistence;
using JobTrail.Domain.Search;
using Microsoft.EntityFrameworkCore;

namespace JobTrail.Application.Search;

public sealed record SearchProfileDto(
    IReadOnlyList<string> SearchTerms,
    string? Location,
    int? RadiusKm,
    IReadOnlyList<string> RequiredWords,
    IReadOnlyList<string> ExcludedWords,
    string? Profile);

/// <summary>The one search profile. Until it is saved for the first time, it is empty.</summary>
public interface ISearchProfileService
{
    Task<SearchProfileDto> GetAsync(CancellationToken cancellationToken);

    Task<SearchProfileDto> UpdateAsync(SearchProfileDto input, CancellationToken cancellationToken);
}

internal sealed class SearchProfileService(IJobTrailDbContext db) : ISearchProfileService
{
    private static readonly SearchProfileDto Empty = new([], null, null, [], [], null);

    public async Task<SearchProfileDto> GetAsync(CancellationToken cancellationToken) =>
        await db.SearchProfiles.FirstOrDefaultAsync(cancellationToken) is { } profile ? ToDto(profile) : Empty;

    public async Task<SearchProfileDto> UpdateAsync(SearchProfileDto input, CancellationToken cancellationToken)
    {
        var details = new SearchProfileDetails(
            input.SearchTerms ?? [], input.Location, input.RadiusKm, input.RequiredWords ?? [], input.ExcludedWords ?? [], input.Profile);
        var profile = await db.SearchProfiles.FirstOrDefaultAsync(cancellationToken);
        if (profile is null)
        {
            profile = new SearchProfile(details);
            db.SearchProfiles.Add(profile);
        }
        else
        {
            profile.Update(details);
        }

        await db.SaveChangesAsync(cancellationToken);
        return ToDto(profile);
    }

    private static SearchProfileDto ToDto(SearchProfile p) =>
        new(p.SearchTerms, p.Location, p.RadiusKm, p.RequiredWords, p.ExcludedWords, p.Profile);
}
