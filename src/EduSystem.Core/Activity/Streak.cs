namespace EduSystem.Core.Activity;

public record Streak(int Current, int Longest, bool IsTodayDone)
{
    public static Streak Calculate(IEnumerable<DateOnly> activeDays, DateOnly today)
    {
        var length = 0;
        var longest = 0;
        DateOnly? previous = null;
        foreach (var day in activeDays.Where(d => d <= today).Distinct().Order())
        {
            length = previous?.AddDays(1) == day ? length + 1 : 1;
            longest = Math.Max(longest, length);
            previous = day;
        }

        // The user still has the rest of today to continue a streak from yesterday.
        var isAlive = previous >= today.AddDays(-1);
        return new Streak(isAlive ? length : 0, longest, previous == today);
    }
}
