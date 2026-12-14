using JobTrail.Application.Postings;
using JobTrail.Application.Research;
using JobTrail.Worker.Jobs;

namespace JobTrail.Worker.Tests;

public class ResearchPostingsJobTests
{
    [Fact]
    public async Task Researches_due_postings()
    {
        var research = new FakeResearch();

        await new ResearchPostingsJob(research).ExecuteAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, research.Runs);
    }

    private sealed class FakeResearch : IPostingResearchService
    {
        public int Runs { get; private set; }

        public Task<int> ResearchDueAsync(CancellationToken cancellationToken)
        {
            Runs++;
            return Task.FromResult(0);
        }

        public Task<JobPostingResponse> ResearchNowAsync(Guid postingId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
