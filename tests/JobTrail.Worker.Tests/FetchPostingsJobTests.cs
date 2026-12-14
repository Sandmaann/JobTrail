using JobTrail.Application.Sources;
using JobTrail.Worker.Jobs;

namespace JobTrail.Worker.Tests;

public class FetchPostingsJobTests
{
    [Fact]
    public async Task Fetches_all_sources()
    {
        var fetcher = new FakeFetcher();

        await new FetchPostingsJob(fetcher).ExecuteAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, fetcher.Fetches);
    }

    private sealed class FakeFetcher : IPostingFetcher
    {
        public int Fetches { get; private set; }

        public Task<IReadOnlyList<FetchRunSummary>> FetchAllAsync(CancellationToken cancellationToken)
        {
            Fetches++;
            return Task.FromResult<IReadOnlyList<FetchRunSummary>>([]);
        }

        public Task<IReadOnlyList<FetchRunSummary>> LatestRunsAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<FetchRunSummary>>([]);
    }
}
