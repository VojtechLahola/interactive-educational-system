using EduSystem.Core.Model;
using EduSystem.Web.Services;

namespace EduSystem.Tests;

public class NextStepTests
{
    [Fact]
    public async Task New_user_starts_with_the_first_lesson()
    {
        using var database = await TestDatabase.CreateAsync();

        var chapters = await GetChaptersAsync(database);

        Assert.Equal("print-text", NextStep.Find(chapters)?.Lesson?.Slug);
        Assert.All(chapters, c => Assert.Equal(0, c.ReadCount));
    }

    [Fact]
    public async Task Skips_lessons_that_are_read()
    {
        using var database = await TestDatabase.CreateAsync();
        var basics = (await GetChaptersAsync(database))[0].Chapter;
        await ReadAsync(database, basics.Lessons[0]);

        var chapters = await GetChaptersAsync(database);

        Assert.Equal(1, chapters[0].ReadCount);
        Assert.Equal(basics.Lessons[1].Id, NextStep.Find(chapters)?.Lesson?.Id);
    }

    [Fact]
    public async Task Offers_the_test_when_the_chapter_is_read()
    {
        using var database = await TestDatabase.CreateAsync();
        var basics = (await GetChaptersAsync(database))[0].Chapter;
        await ReadAsync(database, [.. basics.Lessons]);

        var next = NextStep.Find(await GetChaptersAsync(database));

        Assert.Equal(basics.Id, next?.Chapter.Id);
        Assert.True(next?.IsTest);
    }

    [Fact]
    public async Task Moves_to_the_next_chapter_after_a_passed_test()
    {
        using var database = await TestDatabase.CreateAsync();
        var chapters = await GetChaptersAsync(database);
        await PassAsync(database, chapters[0].Chapter);

        var next = NextStep.Find(await GetChaptersAsync(database));

        Assert.Equal(chapters[1].Chapter.Lessons[0].Id, next?.Lesson?.Id);
    }

    [Fact]
    public void Returns_to_unread_lessons_when_all_chapters_are_passed()
    {
        var chapters = new List<ChapterProgress>
        {
            Finished(CreateChapter(1, 2), 1, 2),
            Finished(CreateChapter(3, 4), 3)
        };

        Assert.Equal(4, NextStep.Find(chapters)?.Lesson?.Id);
    }

    [Fact]
    public void Nothing_is_left_when_everything_is_read_and_passed()
    {
        Assert.Null(NextStep.Find([Finished(CreateChapter(1, 2), 1, 2)]));
    }

    [Fact]
    public async Task Reads_of_other_users_do_not_count()
    {
        using var database = await TestDatabase.CreateAsync();
        var basics = (await GetChaptersAsync(database))[0].Chapter;
        await ReadAsync(database, basics.Lessons[0]);

        var chapters = await new CourseService(database).GetChaptersAsync("csharp", "someone-else");

        Assert.Equal(0, chapters[0].ReadCount);
    }

    private static ChapterProgress Finished(Chapter chapter, params int[] readLessons) =>
        new(chapter, ChapterStatus.Finished, [.. readLessons]);

    private static Chapter CreateChapter(params int[] lessonIds) => new()
    {
        Slug = "chapter",
        Title = "Chapter",
        Summary = "",
        Lessons = [.. lessonIds.Select(id => new Lesson { Id = id, Slug = $"lesson-{id}", Title = "Lesson", Quote = "" })]
    };

    private static Task<List<ChapterProgress>> GetChaptersAsync(TestDatabase database) =>
        new CourseService(database).GetChaptersAsync("csharp", TestDatabase.UserId);

    private static async Task ReadAsync(TestDatabase database, params Lesson[] lessons)
    {
        var progress = new ProgressService(database, TimeProvider.System);
        foreach (var lesson in lessons)
        {
            await progress.MarkAsReadAsync(TestDatabase.UserId, lesson.Id);
        }
    }

    private static async Task PassAsync(TestDatabase database, Chapter chapter)
    {
        var tests = new TestService(database, TimeProvider.System);
        var session = await tests.StartAsync(TestDatabase.UserId, chapter.Id);
        while (await tests.GetNextQuestionAsync(TestDatabase.UserId, session.Id) is { } question)
        {
            await tests.SubmitAnswerAsync(
                TestDatabase.UserId, session.Id, question.Id, question.CorrectIndex, TimeSpan.FromSeconds(10));
        }
    }
}
