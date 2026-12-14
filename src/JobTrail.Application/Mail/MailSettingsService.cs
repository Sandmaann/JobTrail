using JobTrail.Application.Persistence;
using JobTrail.Domain.Mail;
using Microsoft.EntityFrameworkCore;

namespace JobTrail.Application.Mail;

/// <summary>The sender allowlist and the latest alert mail run, for the settings.</summary>
public interface IMailSettingsService
{
    /// <summary>The stored list, or the defaults while nothing is stored.</summary>
    Task<MailSendersDto> GetSendersAsync(CancellationToken cancellationToken);

    Task<MailSendersDto> UpdateSendersAsync(MailSendersDto input, CancellationToken cancellationToken);

    Task<MailRunSummary?> LatestRunAsync(CancellationToken cancellationToken);
}

internal sealed class MailSettingsService(IJobTrailDbContext db) : IMailSettingsService
{
    public async Task<MailSendersDto> GetSendersAsync(CancellationToken cancellationToken) =>
        new((await db.MailSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken))?.AllowedSenders ?? MailSettings.DefaultSenders);

    public async Task<MailSendersDto> UpdateSendersAsync(MailSendersDto input, CancellationToken cancellationToken)
    {
        var settings = await db.MailSettings.FirstOrDefaultAsync(cancellationToken);
        if (settings is null)
        {
            settings = new MailSettings(input.AllowedSenders);
            db.MailSettings.Add(settings);
        }
        else
        {
            settings.Update(input.AllowedSenders);
        }

        await db.SaveChangesAsync(cancellationToken);
        return new MailSendersDto(settings.AllowedSenders);
    }

    public async Task<MailRunSummary?> LatestRunAsync(CancellationToken cancellationToken) =>
        await db.MailRuns.AsNoTracking()
            .OrderByDescending(r => r.StartedAt)
            .Select(r => new MailRunSummary(r.StartedAt, r.FinishedAt, r.Read, r.Extracted, r.Unrecognized, r.Postings, r.New, r.Waiting, r.Error))
            .FirstOrDefaultAsync(cancellationToken);
}
