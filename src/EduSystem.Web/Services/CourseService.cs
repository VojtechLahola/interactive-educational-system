using EduSystem.Core.Model;
using EduSystem.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace EduSystem.Web.Services;

public enum ChapterStatus
{
    Planned,
    Open,

    Current,
    Finished
}

public record ChapterProgress(Chapter Chapter, ChapterStatus Status, HashSet<int> ReadLessonIds)
{
    public int ReadCount => Chapter.Lessons.Count(IsRead);
    public Lesson? FirstUnread => Chapter.Lessons.Find(l => !IsRead(l));

    public bool IsRead(Lesson lesson) => ReadLessonIds.Contains(lesson.Id);
}

public class CourseService(IDbContextFactory<ApplicationDbContext> dbFactory)
{
    public const double PassingShare = 0.6;

    public async Task<List<Course>> GetCoursesAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.Courses.AsNoTracking().OrderBy(c => c.Order).ToListAsync();
    }

    public async Task<List<ChapterProgress>> GetChaptersAsync(string courseSlug, string userId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var chapters = await db.Chapters
            .AsNoTracking()
            .Include(c => c.Lessons.OrderBy(l => l.Order))
            .Where(c => c.Course!.Slug == courseSlug)
            .OrderBy(c => c.Order)
            .ToListAsync();

        var passed = await db.TestSessions
            .Where(s => s.UserId == userId && s.FinishedAt != null)
            .Where(s => s.Answers.Count(a => a.IsCorrect) >= PassingShare * s.Answers.Count)
            .Select(s => s.ChapterId)
            .Distinct()
            .ToListAsync();

        var read = await db.LessonReads
            .Where(r => r.UserId == userId && r.Lesson!.Chapter!.Course!.Slug == courseSlug)
            .Select(r => r.LessonId)
            .ToHashSetAsync();

        var current = chapters.FirstOrDefault(c => c.Lessons.Count > 0 && !passed.Contains(c.Id));
        return chapters.ConvertAll(c => new ChapterProgress(c, GetStatus(c), read));

        ChapterStatus GetStatus(Chapter chapter) => chapter switch
        {
            { Lessons.Count: 0 } => ChapterStatus.Planned,
            _ when passed.Contains(chapter.Id) => ChapterStatus.Finished,
            _ when chapter == current => ChapterStatus.Current,
            _ => ChapterStatus.Open
        };
    }

    public async Task<Chapter?> GetChapterAsync(string courseSlug, string chapterSlug)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.Chapters
            .AsNoTracking()
            .Include(c => c.Course)
            .Include(c => c.Lessons.OrderBy(l => l.Order)).ThenInclude(l => l.Source)
            .SingleOrDefaultAsync(c => c.Course!.Slug == courseSlug && c.Slug == chapterSlug);
    }

    public async Task<List<Source>> GetSourcesAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.Sources.AsNoTracking().OrderBy(s => s.Id).ToListAsync();
    }
}
