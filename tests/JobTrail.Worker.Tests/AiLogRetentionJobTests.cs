using JobTrail.Application.Ai;
using JobTrail.Worker.Jobs;
using Microsoft.Extensions.Logging.Abstractions;

namespace JobTrail.Worker.Tests;

public class AiLogRetentionJobTests
{
    [Fact]
    public async Task Deletes_expired_entries()
    {
        var service = new FakeAiLogService();

        await new AiLogRetentionJob(service, NullLogger<AiLogRetentionJob>.Instance).ExecuteAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, service.ExpiredDeletions);
    }

    private sealed class FakeAiLogService : IAiLogService
    {
        public int ExpiredDeletions { get; private set; }

        public Task<AiLogPage> ListAsync(AiLogQuery query, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<AiLogEntry> GetAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<int> DeleteAllAsync(CancellationToken cancellationToken) => Task.FromResult(0);

        public Task<int> DeleteExpiredAsync(CancellationToken cancellationToken)
        {
            ExpiredDeletions++;
            return Task.FromResult(3);
        }
    }
}
