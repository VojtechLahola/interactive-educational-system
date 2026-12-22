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

        var sessions = await db.TestSessions
            .AsNoTracking()
            .Include(s => s.Chapter)
            .Include(s => s.Answers).ThenInclude(a => a.Question!.Lesson)
            .Where(s => s.UserId == userId && s.FinishedAt != null && s.Chapter!.Course!.Slug == courseSlug)
            .OrderByDescending(s => s.FinishedAt)
            .AsSplitQuery()
            .ToListAsync();

        return new UserStatistics(
            AdaptiveEngine.ToPercent(level),
            sessions.ConvertAll(Summarize),
            sessions
                .SelectMany(s => s.Answers.Select(a => (s.Chapter, Answer: a)))
                .GroupBy(x => x.Answer.Question!.LessonId)
                .Select(g => SummarizeTopic(g.OrderByDescending(x => x.Answer.Id).Take(AnswersPerTopic).ToList()))
                .OrderByDescending(t => t.Share)
                .ToList());
    }

    private static TestSummary Summarize(TestSession session) => new(
        session.Chapter!.Title,
        session.FinishedAt!.Value,
        session.Answers.Count(a => a.IsCorrect),
        session.Answers.Count,
        session.Answers.Average(a => a.Seconds),
        AdaptiveEngine.ToPercent(session.LevelBefore),
        AdaptiveEngine.ToPercent(session.LevelAfter));

    private static TopicSummary SummarizeTopic(List<(Chapter? Chapter, Answer Answer)> answers)
    {
        var chapter = answers[0].Chapter!;
        var lesson = answers[0].Answer.Question!.Lesson!;
        return new TopicSummary(
            lesson.Title, chapter.Title, chapter.Slug, lesson.Slug,
            answers.Count(x => x.Answer.IsCorrect), answers.Count);
    }
}
