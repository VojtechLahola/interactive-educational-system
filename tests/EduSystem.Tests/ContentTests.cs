using Microsoft.EntityFrameworkCore;

namespace EduSystem.Tests;

public class ContentTests
{
    [Fact]
    public async Task Seeding_twice_does_not_duplicate_content()
    {
        using var database = await TestDatabase.CreateAsync();
        await using var db = database.CreateDbContext();
        var before = (await db.Lessons.CountAsync(), await db.Questions.CountAsync(), await db.Sources.CountAsync());

        await database.SeedAsync();

        var after = (await db.Lessons.CountAsync(), await db.Questions.CountAsync(), await db.Sources.CountAsync());
        Assert.Equal(before, after);
        Assert.True(before.Item1 > 0);
    }

    [Fact]
    public async Task Every_lesson_has_a_source_and_valid_steps()
    {
        using var database = await TestDatabase.CreateAsync();
        await using var db = database.CreateDbContext();

        foreach (var lesson in await db.Lessons.Include(l => l.Source).ToListAsync())
        {
            Assert.StartsWith("https://", lesson.Source!.Url);
            Assert.NotEmpty(lesson.Quote);
            Assert.NotEmpty(lesson.Steps);
            Assert.All(lesson.Steps, step => Assert.InRange(step.Line, 1, lesson.CodeLines.Count));
        }
    }

    [Fact]
    public async Task Every_question_has_four_different_options_and_a_valid_answer()
    {
        using var database = await TestDatabase.CreateAsync();
        await using var db = database.CreateDbContext();

        foreach (var question in await db.Questions.ToListAsync())
        {
            Assert.Equal(4, question.Options.Distinct().Count());
            Assert.InRange(question.CorrectIndex, 0, 3);
            Assert.True(question.ExpectedSeconds > 0);
        }
    }

    [Theory]
    [InlineData("csharp")]
    [InlineData("python")]
    [InlineData("javascript")]
    public async Task Every_chapter_of_an_available_course_has_enough_lessons_and_questions(string slug)
    {
        using var database = await TestDatabase.CreateAsync();
        await using var db = database.CreateDbContext();

        var course = await db.Courses
            .Include(c => c.Chapters).ThenInclude(c => c.Lessons)
            .Include(c => c.Chapters).ThenInclude(c => c.Questions)
            .AsSplitQuery()
            .SingleAsync(c => c.Slug == slug);

        Assert.True(course.IsAvailable);
        Assert.Equal(6, course.Chapters.Count);
        Assert.All(course.Chapters, chapter =>
        {
            Assert.True(chapter.Lessons.Count >= 3);
            Assert.True(chapter.Questions.Count >= 10);
            Assert.All(chapter.Lessons, lesson => Assert.Contains(chapter.Questions, q => q.LessonId == lesson.Id));
            Assert.Equal(4, chapter.Questions.Select(q => q.CorrectIndex).Distinct().Count());
        });
    }
}
