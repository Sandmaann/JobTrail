using System.Net;
using System.Net.Http.Json;
using JobTrail.Api.Tests.Infrastructure;
using JobTrail.Application.Mail;
using JobTrail.Domain.Mail;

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
        Assert.Equal(MailSettings.DefaultSenders, (await GetSendersAsync()).AllowedSenders);

        var response = await _api.Client.PutAsJsonAsync("/api/mail/senders", new MailSendersDto(["StepStone.de", "jobs@example.com"]), Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(["stepstone.de", "jobs@example.com"], (await GetSendersAsync()).AllowedSenders);
    }

    [Fact]
    public async Task Invalid_senders_are_rejected()
    {
        var response = await _api.Client.PutAsJsonAsync("/api/mail/senders", new MailSendersDto(["not a sender"]), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task No_run_before_the_first_mail_fetch()
    {
        Assert.Equal(HttpStatusCode.NoContent, (await _api.Client.GetAsync("/api/mail/runs/latest", Ct)).StatusCode);
    }

    [Fact]
    public async Task Mail_settings_require_sign_in()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.Anonymous.GetAsync("/api/mail/senders", Ct)).StatusCode);
    }

    private async Task<MailSendersDto> GetSendersAsync() =>
        (await _api.Client.GetFromJsonAsync<MailSendersDto>("/api/mail/senders", SignedInApi.Json, Ct))!;
}
