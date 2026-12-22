using EduSystem.Core.Model;
using EduSystem.Web.Data;
using EduSystem.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace EduSystem.Tests;

public class NoteServiceTests
{
    [Fact]
    public async Task Saves_a_trimmed_note_and_changes_it()
    {
        using var database = await TestDatabase.CreateAsync();
        var notes = new NoteService(database, TimeProvider.System);
        var lessonId = await GetLessonIdAsync(database, "print-text");

        Assert.Equal("", await notes.GetAsync(TestDatabase.UserId, lessonId));
        Assert.Equal("First", await notes.SaveAsync(TestDatabase.UserId, lessonId, "  First \n"));
        await notes.SaveAsync(TestDatabase.UserId, lessonId, "Second\nline");

        Assert.Equal("Second\nline", await notes.GetAsync(TestDatabase.UserId, lessonId));
    }

    [Fact]
    public async Task Empty_text_deletes_the_note()
    {
        using var database = await TestDatabase.CreateAsync();
        var notes = new NoteService(database, TimeProvider.System);
        var lessonId = await GetLessonIdAsync(database, "print-text");

        await notes.SaveAsync(TestDatabase.UserId, lessonId, "Remember this");
        await notes.SaveAsync(TestDatabase.UserId, lessonId, "   ");

        await using var db = database.CreateDbContext();
        Assert.Empty(await db.LessonNotes.ToListAsync());
    }

    [Fact]
    public async Task Rejects_a_note_that_is_too_long()
    {
        using var database = await TestDatabase.CreateAsync();
        var notes = new NoteService(database, TimeProvider.System);
        var lessonId = await GetLessonIdAsync(database, "print-text");

        await notes.SaveAsync(TestDatabase.UserId, lessonId, new string('a', LessonNote.MaxLength));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => notes.SaveAsync(TestDatabase.UserId, lessonId, new string('b', LessonNote.MaxLength + 1)));

        Assert.StartsWith("a", await notes.GetAsync(TestDatabase.UserId, lessonId));
    }

    [Fact]
    public async Task Notes_belong_to_one_user()
    {
        using var database = await TestDatabase.CreateAsync();
        await AddUserAsync(database, "other-user");
        var notes = new NoteService(database, TimeProvider.System);
        var lessonId = await GetLessonIdAsync(database, "print-text");

        await notes.SaveAsync(TestDatabase.UserId, lessonId, "Mine");
        Assert.Equal("", await notes.GetAsync("other-user", lessonId));
        Assert.Empty(await notes.GetAllAsync("other-user"));

        await notes.SaveAsync("other-user", lessonId, "Theirs");
        await notes.SaveAsync("other-user", lessonId, "");
        Assert.Equal("Mine", await notes.GetAsync(TestDatabase.UserId, lessonId));
    }

    [Fact]
    public async Task Lists_notes_by_chapter_in_course_order()
    {
        using var database = await TestDatabase.CreateAsync();
        var notes = new NoteService(database, TimeProvider.System);
        foreach (var slug in new[] { "for-loop", "comments", "print-text" })
        {
            await notes.SaveAsync(TestDatabase.UserId, await GetLessonIdAsync(database, slug), slug);
        }

        var chapters = await notes.GetAllAsync(TestDatabase.UserId);

        Assert.Equal(["Basics", "Loops"], chapters.Select(c => c.Title));
        Assert.Equal(["print-text", "comments"], chapters[0].Notes.Select(n => n.Text));
        Assert.Equal("learn/csharp/loops/for-loop", chapters[1].Notes[0].LessonUrl);
    }

    private static async Task<int> GetLessonIdAsync(TestDatabase database, string slug)
    {
        await using var db = database.CreateDbContext();
        return await db.Lessons
            .Where(l => l.Slug == slug && l.Chapter!.Course!.Slug == "csharp")
            .Select(l => l.Id)
            .SingleAsync();
    }

    private static async Task AddUserAsync(TestDatabase database, string id)
    {
        await using var db = database.CreateDbContext();
        db.Users.Add(new ApplicationUser { Id = id, UserName = $"{id}@example.com" });
        await db.SaveChangesAsync();
    }
}
