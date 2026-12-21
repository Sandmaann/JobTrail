using System.Net;
using System.Net.Http.Json;
using JobTrail.Api.Tests.Infrastructure;
using JobTrail.Application.Mail;
using JobTrail.Domain.Mail;
using JobTrail.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace JobTrail.Api.Tests.Mail;

public sealed class MailEndpointTests : IAsyncLifetime
{
    private SignedInApi _api = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => _api = await SignedInApi.StartAsync(Ct);

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task Senders_start_with_the_defaults_and_can_be_changed()
    {
        var defaults = await GetSendersAsync();
        Assert.Equal(MailSettings.DefaultSenders, defaults.AllowedSenders);
        Assert.Equal(MailSettings.DefaultAliasDomains, defaults.AliasDomains);

        var response = await _api.Client.PutAsJsonAsync("/api/mail/senders",
            new MailSendersDto(["StepStone.de", "jobs@example.com"], ["PassMail.net", "alias.example"]), Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var changed = await GetSendersAsync();
        Assert.Equal(["stepstone.de", "jobs@example.com"], changed.AllowedSenders);
        Assert.Equal(["passmail.net", "alias.example"], changed.AliasDomains);
    }

    [Fact]
    public async Task Invalid_senders_are_rejected()
    {
        var response = await _api.Client.PutAsJsonAsync("/api/mail/senders", new MailSendersDto(["not a sender"], []), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task No_run_before_the_first_mail_fetch()
    {
        Assert.Equal(new MailStatus(null, 0, null, null), await GetStatusAsync());
    }

    [Fact]
    public async Task Reprocessing_is_requested_once_until_the_worker_picks_it_up()
    {
        var first = await _api.Client.PostAsync("/api/mail/reprocess", null, Ct);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var requested = (await first.Content.ReadFromJsonAsync<MailStatus>(SignedInApi.Json, Ct))!.ReprocessRequestedAt;
        Assert.NotNull(requested);

        await _api.Client.PostAsync("/api/mail/reprocess", null, Ct);

        Assert.Equal(requested, (await GetStatusAsync()).ReprocessRequestedAt);
        Assert.Equal(MailSettings.DefaultSenders, (await GetSendersAsync()).AllowedSenders);
    }

    [Fact]
    public async Task Status_shows_the_latest_run_and_all_unrecognized_mails()
    {
        var start = new DateTimeOffset(2026, 12, 14, 8, 0, 0, TimeSpan.Zero);
        using (var scope = _api.Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JobTrailDbContext>();
            var older = new MailRun(start, "old@mail.example.com");
            older.Finish(new MailRunCounts(Read: 3, Extracted: 1, Unrecognized: 2, Postings: 4, New: 4), start.AddMinutes(1));
            var latest = new MailRun(start.AddMinutes(30), "alerts@mail.example.com");
            latest.Finish(new MailRunCounts(Read: 1, Unrecognized: 1), start.AddMinutes(31), "Login failed");
            db.MailRuns.AddRange(older, latest);
            await db.SaveChangesAsync(Ct);
        }

        var status = await GetStatusAsync();

        Assert.Equal(3, status.UnrecognizedTotal);
        Assert.Equal("alerts@mail.example.com", status.MailboxAddress);
        Assert.Equal((start.AddMinutes(30), 1, "Login failed"), (status.LatestRun!.StartedAt, status.LatestRun.Read, status.LatestRun.Error));
    }

    [Fact]
    public async Task Mail_settings_require_sign_in()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.Anonymous.GetAsync("/api/mail/senders", Ct)).StatusCode);
    }

    private async Task<MailStatus> GetStatusAsync() =>
        (await _api.Client.GetFromJsonAsync<MailStatus>("/api/mail/status", SignedInApi.Json, Ct))!;

    private async Task<MailSendersDto> GetSendersAsync() =>
        (await _api.Client.GetFromJsonAsync<MailSendersDto>("/api/mail/senders", SignedInApi.Json, Ct))!;
}
