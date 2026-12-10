using JobTrail.Application.Activity;
using JobTrail.Domain.Activity;
using JobTrail.Worker.Jobs;
using Microsoft.Extensions.Logging.Abstractions;

namespace JobTrail.Worker.Tests;

public class ActivityLogRetentionJobTests
{
    [Fact]
    public async Task Deletes_expired_activity_entries()
    {
        var service = new FakeActivityService();
        var job = new ActivityLogRetentionJob(service, NullLogger<ActivityLogRetentionJob>.Instance);

        await job.ExecuteAsync(TestContext.Current.CancellationToken);

        Assert.Equal((ActivityLogRetentionJob.JobName, 1), (job.Name, service.ExpiredDeletions));
    }

    private sealed class FakeActivityService : IActivityService
    {
        public int ExpiredDeletions { get; private set; }

        public Task<ActivityPage> ListAsync(ActivityQuery query, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task RecordAccountAsync(ActivityAction action, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<int> DeleteExpiredAsync(CancellationToken cancellationToken)
        {
            ExpiredDeletions++;
            return Task.FromResult(2);
        }
    }
}
