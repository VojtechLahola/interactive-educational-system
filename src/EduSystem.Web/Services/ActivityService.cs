using EduSystem.Core.Activity;
using EduSystem.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace EduSystem.Web.Services;

public record UserActivity(DateOnly Today, IReadOnlyDictionary<DateOnly, int> AnswersByDay)
{
    public const int DailyGoal = 10;

    public Streak Streak { get; } = Streak.Calculate(AnswersByDay.Keys, Today);
    public int TotalAnswers => AnswersByDay.Values.Sum();

    public int AnswersOn(DateOnly day) => AnswersByDay.GetValueOrDefault(day);
}

public class ActivityService(IDbContextFactory<ApplicationDbContext> dbFactory, TimeProvider time)
{
    public async Task<UserActivity> GetAsync(string userId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await LoadActivityAsync(db, userId);
    }

    private async Task<UserActivity> LoadActivityAsync(ApplicationDbContext db, string userId)
    {
        var tests = await CountByDayAsync(db.Answers
            .Where(a => a.TestSession!.UserId == userId)
            .Select(a => a.AnsweredAt));
        var practice = await CountByDayAsync(db.ReviewAnswers
            .Where(a => a.UserId == userId)
            .Select(a => a.AnsweredAt));

        return new UserActivity(
            DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime),
            tests.Concat(practice)
                .GroupBy(d => d.Day)
                .ToDictionary(g => DateOnly.FromDateTime(g.Key), g => g.Sum(d => d.Count)));
    }

    private static Task<List<DayCount>> CountByDayAsync(IQueryable<DateTime> answers) =>
        answers
            .GroupBy(answeredAt => answeredAt.Date)
            .Select(g => new DayCount(g.Key, g.Count()))
            .ToListAsync();

    private record DayCount(DateTime Day, int Count);
}
