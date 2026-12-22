using EduSystem.Core.Exams;
using EduSystem.Core.Model;
using EduSystem.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace EduSystem.Web.Services;

public enum ExamStatus
{
    Locked,
    Ready,
    InProgress,
    Failed,
    Passed
}

public record ExamOverview(ExamStatus Status, int FinishedChapters, int ChapterCount, Exam? Latest);

public record Certificate(string StudentName, Course Course, List<string> Chapters, ExamScore Score, DateTime PassedAt);

public class ExamService(IDbContextFactory<ApplicationDbContext> dbFactory, CourseService courses, TimeProvider time)
{
    private DateTime Now => time.GetUtcNow().UtcDateTime;

    public async Task<ExamOverview> GetOverviewAsync(string userId, string courseSlug)
    {
        var chapters = await courses.GetChaptersAsync(courseSlug, userId);
        var finished = chapters.Count(c => c.Status == ChapterStatus.Finished);
        var latest = await LoadLatestAsync(userId, courseSlug);
        if (latest is { FinishedAt: null } && Now >= ExamRules.Deadline(latest.StartedAt))
        {
            await FinishAsync(userId, latest.Id);
            latest = await LoadLatestAsync(userId, courseSlug);
        }

        var isOpen = chapters.Count > 0 && finished == chapters.Count;
        return new ExamOverview(GetStatus(latest, isOpen), finished, chapters.Count, latest);
    }

    public async Task StartAsync(string userId, string courseSlug)
    {
        var overview = await GetOverviewAsync(userId, courseSlug);
        if (overview.Status != ExamStatus.Ready)
        {
            return;
        }

        await using var db = await dbFactory.CreateDbContextAsync();
        // SQLite locks the database here, so two tabs cannot start two exams at once.
        await using var transaction = await db.Database.BeginTransactionAsync();
        var course = await db.Courses.SingleAsync(c => c.Slug == courseSlug);
        var latestId = overview.Latest?.Id ?? 0;
        if (await db.Exams.AnyAsync(e => e.UserId == userId && e.CourseId == course.Id && e.Id > latestId))
        {
            return;
        }

        var questions = await db.Questions.Where(q => q.Chapter!.CourseId == course.Id).ToListAsync();
        db.Exams.Add(new Exam
        {
            UserId = userId,
            CourseId = course.Id,
            StartedAt = Now,
            Answers = ExamSelection.Pick(questions, ExamRules.QuestionCount, Random.Shared)
                .Select((q, i) => new ExamAnswer { QuestionId = q.Id, Order = i + 1 })
                .ToList()
        });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    // Returns false when the exam is already over, for example after it was handed in from another tab.
    public async Task<bool> AnswerAsync(string userId, int examId, int questionId, int selectedIndex)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var now = Now;
        var exam = await LoadAsync(db, userId, examId);
        if (exam.FinishedAt is not null || now >= ExamRules.Deadline(exam.StartedAt))
        {
            return false;
        }

        var answer = exam.Answers.Single(a => a.QuestionId == questionId);
        ArgumentOutOfRangeException.ThrowIfNegative(selectedIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(selectedIndex, answer.Question!.Options.Count);
        answer.SelectedIndex = selectedIndex;
        answer.AnsweredAt = now;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return true;
    }

    public async Task FinishAsync(string userId, int examId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var exam = await LoadAsync(db, userId, examId);
        if (exam.FinishedAt is not null)
        {
            return;
        }

        // An abandoned exam ended when its time was over, not when somebody opened it again.
        var deadline = ExamRules.Deadline(exam.StartedAt);
        var finishedAt = Now < deadline ? Now : deadline;
        exam.FinishedAt = finishedAt;
        foreach (var answer in exam.Answers.Where(a => !ExamScore.IsCorrect(a)))
        {
            await TestService.PlanReviewAsync(db, userId, answer.QuestionId, finishedAt);
        }

        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    public async Task<Certificate?> GetCertificateAsync(string userId, int examId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var exam = await WithQuestions(db.Exams.AsNoTracking())
            .SingleOrDefaultAsync(e => e.Id == examId && e.UserId == userId && e.FinishedAt != null);
        if (exam is null || ExamScore.Calculate(exam) is not { IsPassed: true } score)
        {
            return null;
        }

        var name = await db.Users.Where(u => u.Id == userId).Select(u => u.DisplayName).SingleAsync();
        var chapters = await db.Chapters
            .Where(c => c.CourseId == exam.CourseId)
            .OrderBy(c => c.Order)
            .Select(c => c.Title)
            .ToListAsync();
        return new Certificate(name, exam.Course!, chapters, score, exam.FinishedAt!.Value);
    }

    private ExamStatus GetStatus(Exam? latest, bool isOpen)
    {
        if (latest is { FinishedAt: null })
        {
            return ExamStatus.InProgress;
        }

        if (latest is { FinishedAt: { } finishedAt })
        {
            if (ExamScore.Calculate(latest).IsPassed)
            {
                return ExamStatus.Passed;
            }

            if (DateOnly.FromDateTime(Now) < ExamRules.NextAttempt(finishedAt))
            {
                return ExamStatus.Failed;
            }
        }

        return isOpen ? ExamStatus.Ready : ExamStatus.Locked;
    }

    private async Task<Exam?> LoadLatestAsync(string userId, string courseSlug)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await WithQuestions(db.Exams.AsNoTracking())
            .Where(e => e.UserId == userId && e.Course!.Slug == courseSlug)
            .OrderByDescending(e => e.Id)
            .FirstOrDefaultAsync();
    }

    private static Task<Exam> LoadAsync(ApplicationDbContext db, string userId, int examId) =>
        db.Exams
            .Include(e => e.Answers).ThenInclude(a => a.Question)
            .SingleAsync(e => e.Id == examId && e.UserId == userId);

    private static IQueryable<Exam> WithQuestions(IQueryable<Exam> exams) =>
        exams
            .Include(e => e.Course)
            .Include(e => e.Answers.OrderBy(a => a.Order)).ThenInclude(a => a.Question!.Chapter)
            .Include(e => e.Answers.OrderBy(a => a.Order)).ThenInclude(a => a.Question!.Lesson!.Source);
}
