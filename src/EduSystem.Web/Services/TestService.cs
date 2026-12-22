using EduSystem.Core.Adaptive;
using EduSystem.Core.Model;
using EduSystem.Core.Practice;
using EduSystem.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace EduSystem.Web.Services;

public class TestService(IDbContextFactory<ApplicationDbContext> dbFactory, TimeProvider time)
{
    public const int QuestionsPerTest = 6;

    public async Task<TestSession> StartAsync(string userId, int chapterId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var unfinished = await db.TestSessions
            .Where(s => s.UserId == userId && s.ChapterId == chapterId && s.FinishedAt == null)
            .OrderByDescending(s => s.Id)
            .FirstOrDefaultAsync();
        var courseId = await db.Chapters.Where(c => c.Id == chapterId).Select(c => c.CourseId).SingleAsync();
        var skill = await db.UserSkills.FindAsync(userId, courseId);
        var level = skill?.Level ?? 0;
        if (unfinished is not null)
        {
            MoveStart(unfinished, level);
            await db.SaveChangesAsync();
            return unfinished;
        }

        var session = new TestSession
        {
            UserId = userId,
            ChapterId = chapterId,
            StartedAt = time.GetUtcNow().UtcDateTime,
            LevelBefore = level,
            LevelAfter = level
        };
        db.TestSessions.Add(session);
        await db.SaveChangesAsync();
        return session;
    }

    public async Task<Question?> GetNextQuestionAsync(string userId, int sessionId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await SelectNextAsync(db, await LoadSessionAsync(db, userId, sessionId));
    }

    // Returns null when the question was already answered in another tab.
    public async Task<Answer?> SubmitAnswerAsync(
        string userId, int sessionId, int questionId, int selectedIndex, TimeSpan duration)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var session = await LoadSessionAsync(db, userId, sessionId);
        var question = await SelectNextAsync(db, session);
        if (question?.Id != questionId)
        {
            return null;
        }

        var courseId = session.Chapter!.CourseId;
        var answersBefore = await db.Answers.CountAsync(a =>
            a.TestSession!.UserId == userId && a.TestSession.Chapter!.CourseId == courseId);
        var isCorrect = selectedIndex == question.CorrectIndex;
        var answer = new Answer
        {
            TestSessionId = session.Id,
            QuestionId = question.Id,
            SelectedIndex = selectedIndex,
            IsCorrect = isCorrect,
            Seconds = duration.TotalSeconds,
            ExpectedChance = AdaptiveEngine.ExpectedChance(session.LevelAfter, question),
            LevelAfter = AdaptiveEngine.UpdateLevel(
                session.LevelAfter, question, isCorrect, duration.TotalSeconds, answersBefore),
            AnsweredAt = time.GetUtcNow().UtcDateTime
        };
        session.Answers.Add(answer);
        session.LevelAfter = answer.LevelAfter;
        if (!isCorrect)
        {
            await PlanReviewAsync(db, userId, question.Id, answer.AnsweredAt);
        }

        if (await SelectNextAsync(db, session) is null)
        {
            session.FinishedAt = answer.AnsweredAt;
            await SaveLevelAsync(db, session);
        }

        await db.SaveChangesAsync();
        return answer;
    }

    public async Task<TestSession> GetResultAsync(string userId, int sessionId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.TestSessions
            .AsNoTracking()
            .Include(s => s.Answers.OrderBy(a => a.Id)).ThenInclude(a => a.Question!.Lesson!.Source)
            .SingleAsync(s => s.Id == sessionId && s.UserId == userId);
    }

    private static Task<TestSession> LoadSessionAsync(ApplicationDbContext db, string userId, int sessionId) =>
        db.TestSessions
            .Include(s => s.Answers)
            .Include(s => s.Chapter)
            .SingleAsync(s => s.Id == sessionId && s.UserId == userId);

    private static async Task<Question?> SelectNextAsync(ApplicationDbContext db, TestSession session)
    {
        if (session.Answers.Count >= QuestionsPerTest)
        {
            return null;
        }

        var answered = session.Answers.Select(a => a.QuestionId).ToHashSet();
        var questions = await db.Questions
            .AsNoTracking()
            .Include(q => q.Lesson)
            .Where(q => q.ChapterId == session.ChapterId)
            .ToListAsync();
        var previousTest = await db.TestSessions
            .Where(s => s.UserId == session.UserId && s.ChapterId == session.ChapterId && s.Id < session.Id)
            .OrderByDescending(s => s.Id)
            .Select(s => s.Answers.Select(a => a.QuestionId).ToList())
            .FirstOrDefaultAsync();

        return AdaptiveEngine.SelectNext(
            session.LevelAfter,
            questions.Where(q => !answered.Contains(q.Id)),
            previousTest?.ToHashSet());
    }

    internal static async Task PlanReviewAsync(ApplicationDbContext db, string userId, int questionId, DateTime now)
    {
        var item = await db.ReviewItems.FindAsync(userId, questionId);
        if (item is null)
        {
            item = new ReviewItem { UserId = userId, QuestionId = questionId };
            db.ReviewItems.Add(item);
        }

        item.Box = LeitnerBoxes.FirstBox;
        item.DueAt = LeitnerBoxes.DueAt(item.Box, now);
    }

    private static async Task SaveLevelAsync(ApplicationDbContext db, TestSession session)
    {
        var courseId = session.Chapter!.CourseId;
        var skill = await db.UserSkills.FindAsync(session.UserId, courseId);
        if (skill is null)
        {
            skill = new UserSkill { UserId = session.UserId, CourseId = courseId };
            db.UserSkills.Add(skill);
        }

        MoveStart(session, skill.Level);
        skill.Level = session.LevelAfter;
    }

    // Another chapter can change the level while this test waits, so only the difference counts.
    private static void MoveStart(TestSession session, double level)
    {
        session.LevelAfter += level - session.LevelBefore;
        session.LevelBefore = level;
    }
}
