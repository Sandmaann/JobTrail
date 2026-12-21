using JobTrail.Api.Tests.Ai;
using JobTrail.Application.Ai;
using JobTrail.Application.Budgets;
using JobTrail.Application.Mail;
using JobTrail.Domain.Budgets;
using JobTrail.Domain.Mail;
using JobTrail.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace JobTrail.Api.Tests.Mail;

public sealed class AlertMailFetcherTests : IAsyncLifetime
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero));
    private readonly FakeMailbox _mailbox = new();
    private readonly FakeProcessor _processor = new();
    private AiTestDatabase _database = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => _database = await AiTestDatabase.CreateAsync(Ct);

    public ValueTask DisposeAsync()
    {
        _database.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Alert_mails_from_allowed_senders_are_processed_and_moved()
    {
        _mailbox.Add("1", "alerts@mail.stepstone.de", "3 neue Jobs");
        _processor.Answer = new AlertMailResult(true, 3, 2);

        var run = await FetchAsync();

        Assert.Equal((1, 1, 0, 3, 2, 0, (string?)null), (run!.Read, run.Extracted, run.Unrecognized, run.Postings, run.New, run.Waiting, run.Error));
        Assert.Equal(["1"], _processor.Mails);
        Assert.Equal([("1", MailTarget.Processed)], _mailbox.Moves);
    }

    [Fact]
    public async Task Mails_from_other_senders_never_reach_the_processor()
    {
        _mailbox.Add("1", "friend@example.com", "Hallo");

        var run = await FetchAsync();

        Assert.Empty(_processor.Mails);
        Assert.Equal([("1", MailTarget.Unrecognized)], _mailbox.Moves);
        Assert.Equal((0, 1), (run!.Extracted, run.Unrecognized));
    }

    [Fact]
    public async Task Forwarded_alert_mails_count_by_their_original_sender()
    {
        _mailbox.Add("1", "me@example.org", "Fwd: Neue Jobs", "Text davor\n---------- Forwarded message ---------\nVon: Indeed <alert@indeed.com>\nBetreff: Neue Jobs");

        await FetchAsync();

        Assert.Equal(["1"], _processor.Mails);
    }

    [Fact]
    public async Task Mails_without_postings_go_to_not_recognized()
    {
        _mailbox.Add("1", "info@linkedin.com", "Bitte bestätige deine Adresse");
        _processor.Answer = new AlertMailResult(false, 0, 0);

        var run = await FetchAsync();

        Assert.Equal([("1", MailTarget.Unrecognized)], _mailbox.Moves);
        Assert.Equal((1, 1), (run!.Extracted, run.Unrecognized));
    }

    [Fact]
    public async Task The_daily_limit_leaves_the_rest_in_the_mailbox_until_raised()
    {
        for (var i = 1; i <= 3; i++)
        {
            _mailbox.Add($"{i}", "alerts@stepstone.de", $"Jobs {i}");
        }

        var first = await FetchAsync(dailyLimit: 2);

        Assert.Equal((2, 1), (first!.Extracted, first.Waiting));
        Assert.Equal(1, (await FetchAsync(dailyLimit: 2))!.Waiting);

        await using (var db = _database.CreateContext())
        {
            await Budgets(db, 2).AllowMoreAsync(AiBudgetKind.MailExtraction, new AllowMoreInput(1), Ct);
        }

        var third = await FetchAsync(dailyLimit: 2);
        Assert.Equal((1, 0), (third!.Extracted, third.Waiting));
        Assert.Equal(["1", "2", "3"], _processor.Mails);
    }

    [Fact]
    public async Task A_mail_is_sent_to_the_ai_only_once_even_when_moving_failed()
    {
        _mailbox.Add("1", "alerts@stepstone.de", "Jobs", messageId: "<abc@stepstone.de>");
        _mailbox.FailMoves = true;

        var failed = await FetchAsync();
        Assert.Equal(("Moving failed.", 1), (failed!.Error, failed.Waiting));
        _mailbox.FailMoves = false;
        await FetchAsync();

        Assert.Equal(["1"], _processor.Mails);
        Assert.Equal([("1", MailTarget.Processed)], _mailbox.Moves);
    }

    [Fact]
    public async Task A_failed_ai_call_ends_the_run_and_the_mail_waits()
    {
        _mailbox.Add("1", "alerts@stepstone.de", "Jobs 1");
        _mailbox.Add("2", "alerts@stepstone.de", "Jobs 2");
        _processor.Fail = true;

        var run = await FetchAsync();

        Assert.Equal((0, 2), (run!.Extracted, run.Waiting));
        Assert.Contains("rate", run.Error);
        Assert.Empty(_mailbox.Moves);
    }

    [Fact]
    public async Task Without_ai_mails_wait()
    {
        _mailbox.Add("1", "alerts@stepstone.de", "Jobs");

        var run = await FetchAsync(provider: new FakeAiProvider { IsConfigured = false });

        Assert.Equal((0, 1), (run!.Extracted, run.Waiting));
        Assert.Empty(_processor.Mails);
    }

    [Fact]
    public async Task Connection_errors_are_logged_in_the_run()
    {
        _mailbox.FailOpen = true;

        var run = await FetchAsync();

        Assert.Equal("Login failed.", run!.Error);
        await using var db = _database.CreateContext();
        Assert.Equal("Login failed.", (await db.MailRuns.SingleAsync(Ct)).Error);
    }

    [Fact]
    public async Task The_run_keeps_the_mailbox_address()
    {
        await FetchAsync();

        await using var db = _database.CreateContext();
        Assert.Equal("alerts@mail.example.com", (await db.MailRuns.SingleAsync(Ct)).MailboxAddress);
    }

    [Fact]
    public async Task Nothing_runs_without_a_mailbox()
    {
        _mailbox.Configured = false;

        Assert.Null(await FetchAsync());
    }

    [Fact]
    public async Task A_changed_allowlist_is_used()
    {
        await using (var db = _database.CreateContext())
        {
            db.MailSettings.Add(new MailSettings(["jobs@example.com"]));
            await db.SaveChangesAsync(Ct);
        }

        _mailbox.Add("1", "alerts@stepstone.de", "Jobs");
        _mailbox.Add("2", "jobs@example.com", "Jobs");

        await FetchAsync();

        Assert.Equal(["2"], _processor.Mails);
    }

    [Fact]
    public async Task Mails_from_a_reverse_alias_count_by_the_original_sender()
    {
        _mailbox.Add("1", "jobs_at_mail_xing_com_abcde@passmail.net", "Neue Jobs");

        await FetchAsync();

        Assert.Equal(["1"], _processor.Mails);
    }

    [Fact]
    public async Task Without_a_request_reprocessing_does_not_open_the_mailbox()
    {
        _mailbox.FailOpen = true;

        Assert.Null(await ReprocessAsync());
        Assert.Equal(0, _mailbox.Restores);
    }

    [Fact]
    public async Task Requested_reprocessing_reads_not_recognized_mails_again_with_the_current_settings()
    {
        await using (var db = _database.CreateContext())
        {
            db.MailSettings.Add(new MailSettings(["xing.com"], []));
            await db.SaveChangesAsync(Ct);
        }

        _mailbox.Add("1", "jobs_at_mail_xing_com_abcde@passmail.net", "Neue Jobs");
        _mailbox.Add("2", "friend@example.com", "Hallo");
        await FetchAsync();
        Assert.Empty(_processor.Mails);
        Assert.Equal(2, _mailbox.Unrecognized.Count);

        await using (var db = _database.CreateContext())
        {
            var settings = await db.MailSettings.SingleAsync(Ct);
            settings.Update(settings.AllowedSenders, ["passmail.net"]);
            settings.RequestReprocess(_time.GetUtcNow());
            await db.SaveChangesAsync(Ct);
        }

        var run = await ReprocessAsync();

        Assert.Equal(["1"], _processor.Mails);
        Assert.Equal((2, 1, 1), (run!.Read, run.Extracted, run.Unrecognized));
        Assert.Equal(["2"], _mailbox.Unrecognized.Select(m => m.Summary.Id));
        await using (var db = _database.CreateContext())
        {
            Assert.Null((await db.MailSettings.SingleAsync(Ct)).ReprocessRequestedAt);
        }

        Assert.Null(await ReprocessAsync());
        Assert.Equal(1, _mailbox.Restores);
    }

    [Fact]
    public async Task A_failing_mailbox_ends_the_reprocess_request()
    {
        await using (var db = _database.CreateContext())
        {
            var settings = new MailSettings(MailSettings.DefaultSenders);
            settings.RequestReprocess(_time.GetUtcNow());
            db.MailSettings.Add(settings);
            await db.SaveChangesAsync(Ct);
        }

        _mailbox.FailOpen = true;

        Assert.Equal("Login failed.", (await ReprocessAsync())!.Error);
        Assert.Null(await ReprocessAsync());
    }

    [Fact]
    public void Mails_without_message_id_get_a_stable_key()
    {
        var mail = new MailSummary("7", null, "alerts@stepstone.de", "Jobs", new DateTimeOffset(2026, 12, 14, 8, 0, 0, TimeSpan.Zero));

        Assert.Equal(AlertMailFetcher.Key(mail), AlertMailFetcher.Key(mail with { Id = "8" }));
        Assert.StartsWith("sha256:", AlertMailFetcher.Key(mail));
        Assert.Equal("<id@example.com>", AlertMailFetcher.Key(mail with { MessageId = " <id@example.com> " }));
    }

    private async Task<MailRunSummary?> FetchAsync() => await FetchAsync(dailyLimit: 20);

    private async Task<MailRunSummary?> ReprocessAsync()
    {
        await using var db = _database.CreateContext();
        var ai = new AiClient(new FakeAiProvider(), db, _time, NullLogger<AiClient>.Instance);
        var fetcher = new AlertMailFetcher(db, _mailbox, _processor, Budgets(db, 20), ai, _time, NullLogger<AlertMailFetcher>.Instance);
        return await fetcher.ReprocessIfRequestedAsync(Ct);
    }

    private async Task<MailRunSummary?> FetchAsync(int dailyLimit = 20, FakeAiProvider? provider = null)
    {
        await using var db = _database.CreateContext();
        var ai = new AiClient(provider ?? new FakeAiProvider(), db, _time, NullLogger<AiClient>.Instance);
        var fetcher = new AlertMailFetcher(db, _mailbox, _processor, Budgets(db, dailyLimit, provider), ai, _time, NullLogger<AlertMailFetcher>.Instance);
        return await fetcher.FetchAsync(Ct);
    }

    private AiBudgetService Budgets(JobTrailDbContext db, int dailyLimit, FakeAiProvider? provider = null) =>
        new(
            db,
            new AiClient(provider ?? new FakeAiProvider(), db, _time, NullLogger<AiClient>.Instance),
            Options.Create(new AiBudgetOptions { MailExtraction = dailyLimit }),
            _time);

    private sealed class FakeProcessor : IAlertMailProcessor
    {
        public List<string> Mails { get; } = [];

        public AlertMailResult Answer { get; set; } = new(true, 1, 1);

        public bool Fail { get; set; }

        public Task<AlertMailResult> ProcessAsync(MailContent mail, CancellationToken cancellationToken)
        {
            if (Fail)
            {
                throw new AiException(AiErrorCodes.RateLimited, "The provider is rate limited.");
            }

            Mails.Add(mail.Summary.Id);
            return Task.FromResult(Answer);
        }
    }
}
