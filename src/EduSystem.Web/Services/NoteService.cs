using EduSystem.Core.Model;
using EduSystem.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace EduSystem.Web.Services;

public record ChapterNotes(string Title, List<NoteSummary> Notes);

public record NoteSummary(string LessonTitle, string LessonUrl, string Text, DateTime UpdatedAt);

public class NoteService(IDbContextFactory<ApplicationDbContext> dbFactory, TimeProvider time)
{
    public async Task<string> GetAsync(string userId, int lessonId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.LessonNotes
            .Where(n => n.UserId == userId && n.LessonId == lessonId)
            .Select(n => n.Text)
            .SingleOrDefaultAsync() ?? "";
    }

    public async Task<string> SaveAsync(string userId, int lessonId, string text)
    {
        text = text.Trim();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(text.Length, LessonNote.MaxLength);

        await using var db = await dbFactory.CreateDbContextAsync();
        var note = await db.LessonNotes.FindAsync(userId, lessonId);
        if (text is "")
        {
            if (note is not null)
            {
                db.LessonNotes.Remove(note);
            }
        }
        else if (note is null)
        {
            db.LessonNotes.Add(new LessonNote
            {
                UserId = userId, LessonId = lessonId, Text = text, UpdatedAt = Now
            });
        }
        else if (note.Text != text)
        {
            note.Text = text;
            note.UpdatedAt = Now;
        }

        await db.SaveChangesAsync();
        return text;
    }

    public async Task<List<ChapterNotes>> GetAllAsync(string userId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var notes = await db.LessonNotes
            .AsNoTracking()
            .Include(n => n.Lesson!.Chapter!.Course)
            .Where(n => n.UserId == userId)
            .OrderBy(n => n.Lesson!.Chapter!.Course!.Order)
            .ThenBy(n => n.Lesson!.Chapter!.Order)
            .ThenBy(n => n.Lesson!.Order)
            .ToListAsync();

        var hasManyCourses = notes.Select(n => n.Lesson!.Chapter!.CourseId).Distinct().Count() > 1;
        return notes
            .GroupBy(n => n.Lesson!.ChapterId)
            .Select(g => new ChapterNotes(
                g.First().Lesson!.Chapter!.GetTitle(hasManyCourses),
                g.Select(Summarize).ToList()))
            .ToList();
    }

    private DateTime Now => time.GetUtcNow().UtcDateTime;

    private static NoteSummary Summarize(LessonNote note)
    {
        var lesson = note.Lesson!;
        var url = $"learn/{lesson.Chapter!.Course!.Slug}/{lesson.Chapter.Slug}/{lesson.Slug}";
        return new NoteSummary(lesson.Title, url, note.Text, note.UpdatedAt);
    }
}
