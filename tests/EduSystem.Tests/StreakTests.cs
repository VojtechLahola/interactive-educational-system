using EduSystem.Core.Activity;

namespace EduSystem.Tests;

public class StreakTests
{
    private static readonly DateOnly Today = new(2026, 3, 2);

    [Fact]
    public void Empty_history_has_no_streak() =>
        Assert.Equal(new Streak(0, 0, false), Calculate());

    [Fact]
    public void Streak_can_end_today() =>
        Assert.Equal(new Streak(3, 3, true), Calculate(0, 1, 2));

    [Fact]
    public void Streak_from_yesterday_is_still_alive() =>
        Assert.Equal(new Streak(2, 2, false), Calculate(1, 2));

    [Fact]
    public void Streak_is_lost_after_a_whole_day_without_answers() =>
        Assert.Equal(new Streak(0, 3, false), Calculate(2, 3, 4));

    [Fact]
    public void Gap_starts_a_new_streak_and_keeps_the_longest() =>
        Assert.Equal(new Streak(2, 4, true), Calculate(0, 1, 3, 4, 5, 6, 9));

    [Fact]
    public void Order_and_repeated_days_do_not_matter() =>
        Assert.Equal(new Streak(3, 3, true), Calculate(2, 0, 1, 0, 2));

    [Fact]
    public void Days_in_the_future_are_ignored() =>
        Assert.Equal(new Streak(1, 1, false), Calculate(-1, 1));

    private static Streak Calculate(params int[] daysAgo) =>
        Streak.Calculate(daysAgo.Select(d => Today.AddDays(-d)), Today);
}
