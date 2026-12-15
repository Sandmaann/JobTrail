using JobTrail.Domain.Common;
using JobTrail.Domain.Postings;

namespace JobTrail.Domain.Tests.Postings;

public class SalaryEstimateTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_posting_keeps_the_latest_estimate_next_to_the_advertised_salary()
    {
        var posting = new JobPosting(Guid.NewGuid(), new JobPostingDetails("Developer", Salary: "ab 50k"), Now);
        Assert.Null(posting.SalaryEstimate);

        posting.RecordSalaryEstimate(new SalaryEstimate(50_000, 60_000, "Erste", ["https://a.example"], Now));
        posting.RecordSalaryEstimate(new SalaryEstimate(55_000, 65_000, " Zweite ", ["https://b.example"], Now.AddHours(1)));

        Assert.Equal("ab 50k", posting.Salary);
        var estimate = Assert.IsType<SalaryEstimate>(posting.SalaryEstimate);
        Assert.Equal((55_000, 65_000, "Zweite", Now.AddHours(1)), (estimate.Min, estimate.Max, estimate.Reasoning, estimate.EstimatedAt));
        Assert.Equal(["https://b.example"], estimate.Sources);
    }

    [Theory]
    [InlineData(60_000, 50_000)]
    [InlineData(-1, 50_000)]
    [InlineData(50_000, SalaryEstimate.MaxSalary + 1)]
    public void An_impossible_range_is_rejected(int min, int max)
    {
        var e = Assert.Throws<DomainException>(() => new SalaryEstimate(min, max, null, [], Now));

        Assert.Equal(DomainErrorCodes.OutOfRange, e.Code);
    }

    [Fact]
    public void Sources_are_trimmed_without_empty_entries_and_duplicates()
    {
        var sources = Enumerable.Range(0, 15).Select(i => $"https://s{i}.example").Prepend(" ").Prepend("https://s0.example ").ToList();

        var estimate = new SalaryEstimate(1, 2, null, sources, Now);

        Assert.Equal(SalaryEstimate.MaxSources, estimate.Sources.Count);
        Assert.Equal("https://s0.example", estimate.Sources[0]);
        Assert.Equal("https://s1.example", estimate.Sources[1]);
    }
}
