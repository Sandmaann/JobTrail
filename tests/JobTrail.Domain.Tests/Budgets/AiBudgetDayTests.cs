using JobTrail.Domain.Budgets;
using JobTrail.Domain.Common;

namespace JobTrail.Domain.Tests.Budgets;

public class AiBudgetDayTests
{
    private static readonly DateOnly Today = new(2026, 12, 14);

    [Fact]
    public void Remaining_uses_the_daily_limit_until_one_is_set_for_the_day()
    {
        var day = new AiBudgetDay(Today, AiBudgetKind.Scoring);
        day.CountCall();
        day.CountCall();

        Assert.Equal(3, day.Remaining(5));

        day.SetLimit(10);

        Assert.Equal((10, 8), (day.EffectiveLimit(5), day.Remaining(5)));
    }

    [Theory]
    [InlineData(50, 50, 10, 60)]
    [InlineData(50, 20, 10, 60)]
    [InlineData(5, 7, 10, 17)]
    public void Allow_adds_calls_to_what_is_left_now(int dailyLimit, int used, int count, int expectedLimit)
    {
        var day = new AiBudgetDay(Today, AiBudgetKind.Scoring);
        for (var i = 0; i < used; i++)
        {
            day.CountCall();
        }

        day.Allow(count, dailyLimit);

        Assert.Equal(expectedLimit, day.Limit);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1001)]
    public void Limit_must_be_in_range(int limit)
    {
        Assert.Equal(DomainErrorCodes.OutOfRange, Assert.Throws<DomainException>(() => new AiBudgetDay(Today, AiBudgetKind.Scoring).SetLimit(limit)).Code);
    }

    [Fact]
    public void Allow_needs_at_least_one()
    {
        Assert.Throws<DomainException>(() => new AiBudgetDay(Today, AiBudgetKind.Scoring).Allow(0, 50));
    }
}
