using JobTrail.Application.Persistence;
using JobTrail.Domain.Postings;
using Microsoft.EntityFrameworkCore;

namespace JobTrail.Application.Postings;

/// <summary>
/// Search over postings. <c>Text</c> matches title, company, place and posting text (case-insensitive, all words);
/// archived postings only with <c>IncludeArchived</c>.
/// </summary>
public sealed record PostingSearchQuery(
    string? Text = null, PostingStatus? Status = null, bool IncludeArchived = false, int Offset = 0, int Limit = 20);

/// <summary>One hit; <c>Url</c> is the link of the first sighting that has one.</summary>
public sealed record PostingSearchHit(
    Guid Id,
    string Title,
    Guid CompanyId,
    string CompanyName,
    string? Location,
    string? Url,
    PostingStatus Status,
    int? Score,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ArchivedAt);

/// <summary>A page of results with the total number of matches.</summary>
public sealed record Page<T>(IReadOnlyList<T> Items, int Total, int Offset);

public interface IPostingSearchService
{
    /// <summary>Newest first. <c>Limit</c> is capped at <see cref="PostingSearchService.MaxLimit"/>.</summary>
    Task<Page<PostingSearchHit>> SearchAsync(PostingSearchQuery query, CancellationToken cancellationToken);
}

internal sealed class PostingSearchService(IJobTrailDbContext db) : IPostingSearchService
{
    public const int MaxLimit = 50;

    public async Task<Page<PostingSearchHit>> SearchAsync(PostingSearchQuery query, CancellationToken cancellationToken)
    {
        var postings = query.IncludeArchived ? db.JobPostings.IncludeArchived() : db.JobPostings;
        var companies = db.Companies.IncludeArchived();
        var rows = postings.Join(companies, p => p.CompanyId, c => c.Id, (p, c) => new { Posting = p, Company = c.Name });
        if (query.Status is { } status)
        {
            rows = rows.Where(r => r.Posting.Status == status);
        }

        foreach (var word in Words(query.Text))
        {
            var pattern = $"%{word}%";
            rows = rows.Where(r =>
                EF.Functions.Like(r.Posting.Title, pattern)
                || EF.Functions.Like(r.Company, pattern)
                || (r.Posting.Location != null && EF.Functions.Like(r.Posting.Location, pattern))
                || (r.Posting.Description != null && EF.Functions.Like(r.Posting.Description, pattern)));
        }

        var total = await rows.CountAsync(cancellationToken);
        var offset = Math.Max(0, query.Offset);
        var page = await rows
            .OrderByDescending(r => r.Posting.CreatedAt)
            .Skip(offset)
            .Take(Math.Clamp(query.Limit, 1, MaxLimit))
            .ToListAsync(cancellationToken);
        return new Page<PostingSearchHit>(
            page.Select(r => new PostingSearchHit(
                r.Posting.Id,
                r.Posting.Title,
                r.Posting.CompanyId,
                r.Company,
                r.Posting.Location,
                r.Posting.Sightings.OrderBy(s => s.SeenAt).Select(s => s.Url).FirstOrDefault(u => u != null),
                r.Posting.Status,
                r.Posting.Score,
                r.Posting.CreatedAt,
                r.Posting.ArchivedAt)).ToList(),
            total,
            offset);
    }

    /// <summary>Words of the search text; LIKE wildcards are matched literally by dropping them.</summary>
    private static IEnumerable<string> Words(string? text) =>
        (text ?? string.Empty)
            .Replace("%", " ", StringComparison.Ordinal)
            .Replace("_", " ", StringComparison.Ordinal)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Take(10);
}
