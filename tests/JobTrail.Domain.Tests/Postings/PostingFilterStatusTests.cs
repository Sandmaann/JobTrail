using JobTrail.Domain.Postings;

namespace JobTrail.Domain.Tests.Postings;

public class PostingFilterStatusTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Filter_dismisses_and_a_status_change_clears_the_reason()
    {
        var posting = new JobPosting(Guid.NewGuid(), new JobPostingDetails("Developer"), Now, PostingStatus.New);

        posting.DismissByFilter(new PostingFilter(FilterReason.ExcludedWord, "Praktikum"));

        Assert.Equal((PostingStatus.Dismissed, new PostingFilter(FilterReason.ExcludedWord, "Praktikum")), (posting.Status, posting.Filter));

        posting.ChangeStatus(PostingStatus.New);

        Assert.Null(posting.Filter);
    }
}
