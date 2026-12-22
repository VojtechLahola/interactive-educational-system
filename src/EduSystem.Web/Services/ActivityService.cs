using EduSystem.Core.Activity;
using EduSystem.Core.Exams;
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

public record Achievement(string Name, string Mark, string Condition, bool IsEarned);

public class ActivityService(IDbContextFactory<ApplicationDbContext> dbFactory, TimeProvider time)
{
    public const string LoopMark = "loop";

    public async Task<UserActivity> GetAsync(string userId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await LoadActivityAsync(db, userId);
    }

    public async Task<List<Achievement>> GetAchievementsAsync(string userId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var activity = await LoadActivityAsync(db, userId);
        var longestStreak = activity.Streak.Longest;
        var answers = activity.TotalAnswers;
        var finishedTests = db.TestSessions.Where(s => s.UserId == userId && s.FinishedAt != null);
        var reads = db.LessonReads.Where(r => r.UserId == userId);

        return
        [
            new("First lesson", "{ }", "Read a lesson", await reads.AnyAsync()),
            new("Whole chapter", ";", "Read all lessons of a chapter", await db.Chapters.AnyAsync(c =>
                c.Lessons.Count > 0 && c.Lessons.All(l => reads.Any(r => r.LessonId == l.Id)))),
            new("First test", "?", "Finish a test", await finishedTests.AnyAsync()),
            new("Perfect test", "6/6", "Answer a whole test right",
                await finishedTests.AnyAsync(s => s.Answers.Count > 0 && s.Answers.All(a => a.IsCorrect))),
            new("Final exam", "20", "Pass a final exam", await db.Exams.AnyAsync(e =>
                e.UserId == userId && e.FinishedAt != null && e.Answers.Count > 0
                && e.Answers.Count(a => a.SelectedIndex == a.Question!.CorrectIndex) * 100
                    >= e.Answers.Count * ExamRules.PassingPercent)),
            new("Second chance", LoopMark, "Fix a mistake in practice",
                await db.ReviewAnswers.AnyAsync(a => a.UserId == userId && a.IsCorrect)),
            new("Three days", "3", "Reach a 3 day streak", longestStreak >= 3),
            new("Full week", "7", "Reach a 7 day streak", longestStreak >= 7),
            new("Hundred answers", "100",
                answers < 100 ? $"{answers} of 100 questions" : "Answer 100 questions", answers >= 100)
        ];
    }

    private async Task<UserActivity> LoadActivityAsync(ApplicationDbContext db, string userId)
    {
        var tests = await CountByDayAsync(db.Answers
            .Where(a => a.TestSession!.UserId == userId)
            .Select(a => a.AnsweredAt));
        var practice = await CountByDayAsync(db.ReviewAnswers
            .Where(a => a.UserId == userId)
            .Select(a => a.AnsweredAt));
        var exams = await CountByDayAsync(db.Exams
            .Where(e => e.UserId == userId)
            .SelectMany(e => e.Answers)
            .Where(a => a.AnsweredAt != null)
            .Select(a => a.AnsweredAt!.Value));

        return new UserActivity(
            DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime),
            tests.Concat(practice).Concat(exams)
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
