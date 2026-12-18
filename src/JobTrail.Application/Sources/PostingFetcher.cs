using JobTrail.Application.Activity;
using JobTrail.Application.Persistence;
using JobTrail.Application.Places;
using JobTrail.Domain.Activity;
using JobTrail.Domain.Sources;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace JobTrail.Application.Sources;

/// <summary>Fetches all enabled job sources once, and lists the last run of each source.</summary>
public interface IPostingFetcher
{
    /// <summary>Runs every enabled source; a failing source does not stop the others. Nothing happens without search terms.</summary>
    Task<IReadOnlyList<FetchRunSummary>> FetchAllAsync(CancellationToken cancellationToken);

    /// <summary>The latest run of each source, newest first.</summary>
    Task<IReadOnlyList<FetchRunSummary>> LatestRunsAsync(CancellationToken cancellationToken);
}

internal sealed partial class PostingFetcher(
    IJobTrailDbContext db,
    IEnumerable<IJobSourceProvider> providers,
    IPostingIntake intake,
    PlaceService places,
    ActivityScope activity,
    TimeProvider time,
    ILogger<PostingFetcher> logger) : IPostingFetcher
{
    /// <summary>Runs older than this are deleted after each fetch.</summary>
    private static readonly TimeSpan RunRetention = TimeSpan.FromDays(90);

    public async Task<IReadOnlyList<FetchRunSummary>> FetchAllAsync(CancellationToken cancellationToken)
    {
        var profile = await db.SearchProfiles.FirstOrDefaultAsync(cancellationToken);
        if (profile is null || profile.SearchTerms.Count == 0)
        {
            LogNoSearchTerms();
            return [];
        }

        var runs = new List<FetchRun>();
        foreach (var provider in providers.Where(p => p.IsEnabled))
        {
            runs.Add(await RunAsync(provider, profile, cancellationToken));
        }

        var cutoff = time.GetUtcNow() - RunRetention;
        await db.FetchRuns.Where(r => r.StartedAt < cutoff).ExecuteDeleteAsync(cancellationToken);
        return runs.Select(ToSummary).ToList();
    }

    public async Task<IReadOnlyList<FetchRunSummary>> LatestRunsAsync(CancellationToken cancellationToken)
    {
        var runs = await db.FetchRuns.ToListAsync(cancellationToken);
        return runs
            .GroupBy(r => r.Source)
            .Select(g => g.MaxBy(r => r.StartedAt)!)
            .OrderByDescending(r => r.StartedAt)
            .Select(ToSummary)
            .ToList();
    }

    private async Task<FetchRun> RunAsync(IJobSourceProvider provider, Domain.Search.SearchProfile profile, CancellationToken cancellationToken)
    {
        var run = new FetchRun(provider.Name, time.GetUtcNow());
        db.FetchRuns.Add(run);
        await db.SaveChangesAsync(cancellationToken);

        var fetched = 0;
        var added = 0;
        var filtered = 0;
        try
        {
            var postings = await provider.FetchAsync(profile, cancellationToken);
            fetched = postings.Count;
            foreach (var posting in postings)
            {
                if (await intake.IsKnownAsync(provider.Name, posting, cancellationToken))
                {
                    continue;
                }

                var complete = await provider.LoadDetailsAsync(posting, cancellationToken);
                switch (await intake.AddAsync(provider.Name, complete, PostingFilters.Check(places.WithDistance(complete, profile), profile), cancellationToken))
                {
                    case IntakeResult.NewPosting:
                        added++;
                        break;
                    case IntakeResult.Filtered:
                        filtered++;
                        break;
                }
            }

            run.Finish(fetched, added, time.GetUtcNow(), filtered: filtered);
            using (activity.Begin(ActivityAction.Fetched))
            {
                await db.SaveChangesAsync(cancellationToken);
            }

            LogFetched(provider.Name, fetched, added, filtered);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            LogFailed(ex, provider.Name);
            DiscardPendingPostings();
            run.Finish(fetched, 0, time.GetUtcNow(), ex.Message);
            await db.SaveChangesAsync(cancellationToken);
        }

        return run;
    }

    /// <summary>After a failure, nothing of the failed run is stored except the run itself.</summary>
    private void DiscardPendingPostings()
    {
        if (db is not DbContext context)
        {
            return;
        }

        foreach (var entry in context.ChangeTracker.Entries().Where(e => e.State == EntityState.Added && e.Entity is not FetchRun).ToList())
        {
            entry.State = EntityState.Detached;
        }
    }

    private static FetchRunSummary ToSummary(FetchRun r) => new(r.Source, r.StartedAt, r.FinishedAt, r.Fetched, r.New, r.Filtered, r.Error);

    [LoggerMessage(Level = LogLevel.Information, Message = "No search terms in the search profile; fetching skipped")]
    private partial void LogNoSearchTerms();

    [LoggerMessage(Level = LogLevel.Information, Message = "Fetched {Fetched} postings from {Source}, {New} new, {Filtered} filtered")]
    private partial void LogFetched(string source, int fetched, int @new, int filtered);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Fetching from {Source} failed")]
    private partial void LogFailed(Exception exception, string source);
}
