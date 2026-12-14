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

        Assert.Equal(1, fetcher.Runs);
    }

    private sealed class FakeFetcher : IAlertMailFetcher
    {
        public int Runs { get; private set; }

        public Task<MailRunSummary?> FetchAsync(CancellationToken cancellationToken)
        {
            Runs++;
            return Task.FromResult<MailRunSummary?>(null);
        }
    }
}
