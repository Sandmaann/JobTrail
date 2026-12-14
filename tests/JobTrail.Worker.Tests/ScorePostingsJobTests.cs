using JobTrail.Application.Scoring;
using JobTrail.Worker.Jobs;

namespace JobTrail.Worker.Tests;

public class ScorePostingsJobTests
{
    [Fact]
    public async Task Scores_due_postings()
    {
        var scoring = new FakeScoring();

        await new ScorePostingsJob(scoring).ExecuteAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, scoring.Runs);
    }

    private sealed class FakeScoring : IScoringService
    {
        public int Runs { get; private set; }

        public Task<int> ScoreDueAsync(CancellationToken cancellationToken)
        {
            Runs++;
            return Task.FromResult(0);
        }

        public Task<ScoringStatus> GetStatusAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<ScoringStatus> ScoreMoreAsync(ScoreMoreInput input, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<ScoringStatus> SetTodayLimitAsync(TodayLimitInput input, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
