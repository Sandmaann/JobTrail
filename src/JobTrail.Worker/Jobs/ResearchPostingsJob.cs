using JobTrail.Application.Research;
using JobTrail.Application.Scheduling;

namespace JobTrail.Worker.Jobs;

/// <summary>Looks for the originals of pending postings on the web within today's research limit.</summary>
public sealed class ResearchPostingsJob(IPostingResearchService research) : IScheduledJob
{
    public const string JobName = "ResearchPostings";

    public string Name => JobName;

    public Task ExecuteAsync(CancellationToken cancellationToken) => research.ResearchDueAsync(cancellationToken);
}
