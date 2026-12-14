using JobTrail.Application.Scheduling;
using JobTrail.Application.Scoring;

namespace JobTrail.Worker.Jobs;

/// <summary>Scores new postings with AI within today's limit; also picks up a limit raised by hand in the app.</summary>
public sealed class ScorePostingsJob(IScoringService scoring) : IScheduledJob
{
    public const string JobName = "ScorePostings";

    public string Name => JobName;

    public Task ExecuteAsync(CancellationToken cancellationToken) => scoring.ScoreDueAsync(cancellationToken);
}
