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

    [Fact]
    public void Postings_need_no_research_unless_marked()
    {
        var posting = new JobPosting(Guid.NewGuid(), new JobPostingDetails("Software Developer"), Now, PostingStatus.New);
        Assert.Equal(PostingDataState.NotRequired, posting.DataState);

        posting.MarkForResearch();

        Assert.Equal(PostingDataState.Pending, posting.DataState);
        Assert.Null(posting.ResearchedAt);
    }

    [Fact]
    public void Research_of_a_new_posting_clears_its_score_so_it_is_scored_again()
    {
        var posting = new JobPosting(Guid.NewGuid(), new JobPostingDetails("Software Developer"), Now, PostingStatus.New);
        posting.MarkForResearch();
        posting.SetScore(60, "Teilweise.", null, Now);

        posting.RecordResearch(PostingDataState.Found, " Gefunden. ", Now.AddHours(1));

        Assert.Equal((PostingDataState.Found, "Gefunden.", Now.AddHours(1)), (posting.DataState, posting.DataNote, posting.ResearchedAt));
        Assert.Null(posting.Score);
        Assert.Null(posting.ScoredAt);
    }

    [Fact]
    public void Research_of_a_posting_sorted_by_hand_keeps_its_score()
    {
        var posting = new JobPosting(Guid.NewGuid(), new JobPostingDetails("Software Developer"), Now, PostingStatus.Interesting);
        posting.SetScore(60, "Teilweise.", null, Now);

        posting.RecordResearch(PostingDataState.NotFound, null, Now);

        Assert.Equal(60, posting.Score);
    }

    [Theory]
    [InlineData(PostingDataState.NotRequired)]
    [InlineData(PostingDataState.Pending)]
    [InlineData((PostingDataState)99)]
    public void Research_ends_as_found_not_found_or_contradictory(PostingDataState state)
    {
        var posting = new JobPosting(Guid.NewGuid(), new JobPostingDetails("Software Developer"), Now, PostingStatus.New);

        var error = Assert.Throws<DomainException>(() => posting.RecordResearch(state, null, Now));

        Assert.Equal(DomainErrorCodes.OutOfRange, error.Code);
    }
}
