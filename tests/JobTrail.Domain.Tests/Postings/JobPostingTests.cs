using JobTrail.Domain.Common;
using JobTrail.Domain.Postings;

namespace JobTrail.Domain.Tests.Postings;

public class JobPostingTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Postings_entered_by_hand_start_as_interesting()
    {
        var posting = new JobPosting(Guid.NewGuid(), new JobPostingDetails("Software Developer"), Now);

        Assert.Equal(PostingStatus.Interesting, posting.Status);
        Assert.Null(posting.Score);
    }

    [Fact]
    public void Postings_from_the_worker_start_as_new()
    {
        var posting = new JobPosting(Guid.NewGuid(), new JobPostingDetails("Software Developer"), Now, PostingStatus.New);

        Assert.Equal(PostingStatus.New, posting.Status);
    }

    [Theory]
    [InlineData(PostingStatus.New, PostingStatus.Interesting)]
    [InlineData(PostingStatus.New, PostingStatus.Dismissed)]
    [InlineData(PostingStatus.Dismissed, PostingStatus.New)]
    [InlineData(PostingStatus.Interesting, PostingStatus.Dismissed)]
    public void Status_can_change_to_any_other(PostingStatus from, PostingStatus to)
    {
        var posting = new JobPosting(Guid.NewGuid(), new JobPostingDetails("Software Developer"), Now, from);

        posting.ChangeStatus(to);

        Assert.Equal(to, posting.Status);
    }

    [Fact]
    public void Unknown_status_is_rejected()
    {
        var posting = new JobPosting(Guid.NewGuid(), new JobPostingDetails("Software Developer"), Now);

        var error = Assert.Throws<DomainException>(() => posting.ChangeStatus((PostingStatus)42));

        Assert.Equal(DomainErrorCodes.OutOfRange, error.Code);
    }

    [Fact]
    public void Score_is_stored_with_reasons()
    {
        var posting = new JobPosting(Guid.NewGuid(), new JobPostingDetails("Software Developer"), Now, PostingStatus.New);

        posting.SetScore(82, " Fits the stack. ", "  ", Now);

        Assert.Equal((82, "Fits the stack.", (string?)null, (DateTimeOffset?)Now),
            (posting.Score, posting.ScoreReasoning, posting.ScoreGaps, posting.ScoredAt));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void Score_must_be_between_0_and_100(int score)
    {
        var posting = new JobPosting(Guid.NewGuid(), new JobPostingDetails("Software Developer"), Now);

        var error = Assert.Throws<DomainException>(() => posting.SetScore(score, null, null, Now));

        Assert.Equal(DomainErrorCodes.OutOfRange, error.Code);
    }

    [Fact]
    public void Sighting_keeps_the_external_id_of_the_source()
    {
        var posting = new JobPosting(Guid.NewGuid(), new JobPostingDetails("Software Developer"), Now, PostingStatus.New);

        var sighting = posting.AddSighting("Bundesagentur", "https://jobs.example.com/1", Now, "{}", " 10000-1234567890-S ");

        Assert.Equal("10000-1234567890-S", sighting.ExternalId);
    }
}
