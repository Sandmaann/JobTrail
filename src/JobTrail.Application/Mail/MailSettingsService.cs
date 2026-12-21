using JobTrail.Application.Persistence;
using JobTrail.Domain.Mail;
using Microsoft.EntityFrameworkCore;

namespace JobTrail.Application.Mail;

/// <summary>The sender allowlist and the state of the alert mail source, for the settings.</summary>
public interface IMailSettingsService
{
    /// <summary>The stored list, or the defaults while nothing is stored.</summary>
    Task<MailSendersDto> GetSendersAsync(CancellationToken cancellationToken);

    Task<MailSendersDto> UpdateSendersAsync(MailSendersDto input, CancellationToken cancellationToken);

    Task<MailStatus> StatusAsync(CancellationToken cancellationToken);

    /// <summary>Asks the worker to read the mails in the "not recognized" folder again with the current settings.</summary>
    Task<MailStatus> RequestReprocessAsync(CancellationToken cancellationToken);
}

internal sealed class MailSettingsService(IJobTrailDbContext db, TimeProvider time) : IMailSettingsService
{
    public async Task<MailSendersDto> GetSendersAsync(CancellationToken cancellationToken) =>
        await db.MailSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken) is { } settings
            ? new MailSendersDto(settings.AllowedSenders, settings.AliasDomains)
            : new MailSendersDto(MailSettings.DefaultSenders, MailSettings.DefaultAliasDomains);

    public async Task<MailSendersDto> UpdateSendersAsync(MailSendersDto input, CancellationToken cancellationToken)
    {
        var settings = await db.MailSettings.FirstOrDefaultAsync(cancellationToken);
        if (settings is null)
        {
            settings = new MailSettings(input.AllowedSenders, input.AliasDomains);
            db.MailSettings.Add(settings);
        }
        else
        {
            settings.Update(input.AllowedSenders, input.AliasDomains);
        }

        await db.SaveChangesAsync(cancellationToken);
        return new MailSendersDto(settings.AllowedSenders, settings.AliasDomains);
    }

    public async Task<MailStatus> RequestReprocessAsync(CancellationToken cancellationToken)
    {
        var settings = await db.MailSettings.FirstOrDefaultAsync(cancellationToken);
        if (settings is null)
        {
            settings = new MailSettings(MailSettings.DefaultSenders);
            db.MailSettings.Add(settings);
        }

        settings.RequestReprocess(time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return await StatusAsync(cancellationToken);
    }

    public async Task<MailStatus> StatusAsync(CancellationToken cancellationToken)
    {
        var latest = await db.MailRuns.AsNoTracking()
            .OrderByDescending(r => r.StartedAt)
            .Select(r => new MailRunSummary(r.StartedAt, r.FinishedAt, r.Read, r.Extracted, r.Unrecognized, r.Postings, r.New, r.Waiting, r.Error))
            .FirstOrDefaultAsync(cancellationToken);
        var address = await db.MailRuns.AsNoTracking()
            .OrderByDescending(r => r.StartedAt)
            .Select(r => r.MailboxAddress)
            .FirstOrDefaultAsync(cancellationToken);
        var unrecognized = await db.MailRuns.SumAsync(r => r.Unrecognized, cancellationToken);
        var requested = await db.MailSettings.AsNoTracking().Select(s => s.ReprocessRequestedAt).FirstOrDefaultAsync(cancellationToken);
        return new MailStatus(latest, unrecognized, address, requested);
    }
}
