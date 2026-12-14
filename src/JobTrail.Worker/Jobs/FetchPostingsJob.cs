using JobTrail.Application.Scheduling;
using JobTrail.Application.Sources;

namespace JobTrail.Worker.Jobs;

/// <summary>Fetches new postings from all enabled job sources into the inbox.</summary>
public sealed class FetchPostingsJob(IPostingFetcher fetcher) : IScheduledJob
{
    public const string JobName = "FetchPostings";

    public string Name => JobName;

    public Task ExecuteAsync(CancellationToken cancellationToken) => fetcher.FetchAllAsync(cancellationToken);
}
