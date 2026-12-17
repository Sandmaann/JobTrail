using JobTrail.Application.Persistence;
using JobTrail.Domain.Documents;
using Microsoft.EntityFrameworkCore;

namespace JobTrail.Application.Documents;

/// <param name="NetworkPath">How the user's computer reaches the documents folder; null when not set.</param>
public sealed record DocumentSettingsDto(string? NetworkPath);

/// <summary>The settings of the documents folder. Until they are saved for the first time, they are empty.</summary>
public interface IDocumentSettingsService
{
    Task<DocumentSettingsDto> GetAsync(CancellationToken cancellationToken);

    Task<DocumentSettingsDto> UpdateAsync(DocumentSettingsDto input, CancellationToken cancellationToken);
}

internal sealed class DocumentSettingsService(IJobTrailDbContext db) : IDocumentSettingsService
{
    public async Task<DocumentSettingsDto> GetAsync(CancellationToken cancellationToken) =>
        new((await db.DocumentSettings.FirstOrDefaultAsync(cancellationToken))?.NetworkPath);

    public async Task<DocumentSettingsDto> UpdateAsync(DocumentSettingsDto input, CancellationToken cancellationToken)
    {
        var settings = await db.DocumentSettings.FirstOrDefaultAsync(cancellationToken);
        if (settings is null)
        {
            settings = new DocumentSettings(input.NetworkPath);
            db.DocumentSettings.Add(settings);
        }
        else
        {
            settings.Update(input.NetworkPath);
        }

        await db.SaveChangesAsync(cancellationToken);
        return new DocumentSettingsDto(settings.NetworkPath);
    }
}
