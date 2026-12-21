using JobTrail.Application.Mail;
using JobTrail.Worker.Jobs;

namespace JobTrail.Worker.Tests;

public class FetchAlertMailsJobTests
{
    [Fact]
    public async Task Fetches_alert_mails()
    {
        var fetcher = new FakeFetcher();

        await new FetchAlertMailsJob(fetcher).ExecuteAsync(TestContext.Current.CancellationToken);

        Assert.Equal((1, 0), (fetcher.Runs, fetcher.ReprocessChecks));
    }

    [Fact]
    public async Task Reprocess_job_only_checks_for_a_request()
    {
        var fetcher = new FakeFetcher();

        await new ReprocessAlertMailsJob(fetcher).ExecuteAsync(TestContext.Current.CancellationToken);

        Assert.Equal((0, 1), (fetcher.Runs, fetcher.ReprocessChecks));
    }

    private sealed class FakeFetcher : IAlertMailFetcher
    {
        public int Runs { get; private set; }

        public int ReprocessChecks { get; private set; }

        public Task<MailRunSummary?> FetchAsync(CancellationToken cancellationToken)
        {
            Runs++;
            return Task.FromResult<MailRunSummary?>(null);
        }

        public Task<MailRunSummary?> ReprocessIfRequestedAsync(CancellationToken cancellationToken)
        {
            ReprocessChecks++;
            return Task.FromResult<MailRunSummary?>(null);
        }
    }
}
