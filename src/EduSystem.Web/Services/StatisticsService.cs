using EduSystem.Core.Adaptive;
using EduSystem.Core.Model;
using EduSystem.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace EduSystem.Web.Services;

public record UserStatistics(int Level, List<TestSummary> Tests, List<TopicSummary> Topics)
{
    public TopicSummary? WeakestTopic => Topics.LastOrDefault(t => t.IsWeak);
}

public record TestSummary(
    string ChapterTitle, DateTime FinishedAt, int Correct, int Total, double AverageSeconds,
    int LevelBefore, int LevelAfter);

public record TopicSummary(string Title, string ChapterTitle, string ChapterSlug, string LessonSlug, int Correct, int Total)
{
    private const double WeakShare = 0.6;
    private const int MinimumAnswers = 2;

    public double Share => (double)Correct / Total;
    public bool IsWeak => Total >= MinimumAnswers && Share < WeakShare;
}

public class StatisticsService(IDbContextFactory<ApplicationDbContext> dbFactory)
{
    private const int AnswersPerTopic = 10;

    public async Task<List<Course>> GetTestedCoursesAsync(string userId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.Courses
            .AsNoTracking()
            .Select(c => new
            {
                Course = c,
                LastResult = db.TestSessions
                    .Where(s => s.UserId == userId && s.Chapter!.CourseId == c.Id)
                    .Max(s => s.FinishedAt)
            })
            .Where(x => x.LastResult != null)
            .OrderByDescending(x => x.LastResult)
            .Select(x => x.Course)
            .ToListAsync();
    }

    public async Task<UserStatistics> GetAsync(string userId, string courseSlug)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var level = await db.UserSkills
            .Where(s => s.UserId == userId && s.Course!.Slug == courseSlug)
            .Select(s => s.Level)
            .SingleOrDefaultAsync();

        var finished = db.TestSessions
            .Where(s => s.UserId == userId && s.FinishedAt != null && s.Chapter!.Course!.Slug == courseSlug);
        var tests = await finished
            .OrderByDescending(s => s.FinishedAt)
            .Select(s => new TestSummary(
                s.Chapter!.Title,
                s.FinishedAt!.Value,
                s.Answers.Count(a => a.IsCorrect),
                s.Answers.Count,
                s.Answers.Average(a => a.Seconds),
                AdaptiveEngine.ToPercent(s.LevelBefore),
                AdaptiveEngine.ToPercent(s.LevelAfter)))
            .ToListAsync();

        var answers = await finished
            .SelectMany(s => s.Answers)
            .OrderByDescending(a => a.Id)
            .Select(a => new { a.Question!.LessonId, a.IsCorrect })
            .ToListAsync();
        var lessons = await db.Lessons
            .Where(l => l.Chapter!.Course!.Slug == courseSlug)
            .Select(l => new { l.Id, l.Title, l.Slug, ChapterTitle = l.Chapter!.Title, ChapterSlug = l.Chapter.Slug })
            .ToDictionaryAsync(l => l.Id);

        var topics = answers
            .GroupBy(a => a.LessonId, a => a.IsCorrect)
            .Select(g => SummarizeTopic(g.Key, g.Take(AnswersPerTopic).ToList()))
            .OrderByDescending(t => t.Share)
            .ToList();
        return new UserStatistics(AdaptiveEngine.ToPercent(level), tests, topics);

        TopicSummary SummarizeTopic(int lessonId, List<bool> results)
        {
            var lesson = lessons[lessonId];
            return new TopicSummary(
                lesson.Title, lesson.ChapterTitle, lesson.ChapterSlug, lesson.Slug,
                results.Count(isCorrect => isCorrect), results.Count);
        }
    }
}
