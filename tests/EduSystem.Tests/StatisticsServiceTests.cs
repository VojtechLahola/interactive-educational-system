using EduSystem.Core.Adaptive;
using EduSystem.Core.Model;
using EduSystem.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace EduSystem.Tests;

public class StatisticsServiceTests
{
    [Fact]
    public async Task New_user_has_an_average_level_and_no_results()
    {
        using var database = await TestDatabase.CreateAsync();

        var statistics = await new StatisticsService(database).GetAsync(TestDatabase.UserId, "csharp");

        Assert.Equal(50, statistics.Level);
        Assert.Empty(statistics.Tests);
        Assert.Null(statistics.WeakestTopic);
    }

    [Fact]
    public async Task Counts_answers_by_topic_and_finds_the_weakest_one()
    {
        using var database = await TestDatabase.CreateAsync();
        var tests = new TestService(database, TimeProvider.System);
        await using var db = database.CreateDbContext();
        var chapterId = await db.Chapters.Where(c => c.Course!.Slug == "csharp" && c.Slug == "loops").Select(c => c.Id).SingleAsync();

        // The user knows everything except for loops.
        for (var test = 0; test < 2; test++)
        {
            var session = await tests.StartAsync(TestDatabase.UserId, chapterId);
            while (await tests.GetNextQuestionAsync(TestDatabase.UserId, session.Id) is { } question)
            {
                var index = question.Lesson!.Slug == "for-loop"
                    ? (question.CorrectIndex + 1) % question.Options.Count
                    : question.CorrectIndex;
                await tests.SubmitAnswerAsync(
                    TestDatabase.UserId, session.Id, question.Id, index, TimeSpan.FromSeconds(12));
            }
        }

        var statistics = await new StatisticsService(database).GetAsync(TestDatabase.UserId, "csharp");

        Assert.Equal(2, statistics.Tests.Count);
        Assert.Equal(12, statistics.Tests[0].AverageSeconds, 3);
        Assert.Equal(statistics.Level, statistics.Tests[0].LevelAfter);
        Assert.Equal("for-loop", statistics.WeakestTopic?.LessonSlug);
        Assert.Equal(12, statistics.Topics.Sum(t => t.Total));
        Assert.InRange(statistics.Level, 0, AdaptiveEngine.ToPercent(10));
    }

    [Fact]
    public async Task Newest_test_is_the_one_that_was_finished_last()
    {
        using var database = await TestDatabase.CreateAsync();
        var tests = new TestService(database, TimeProvider.System);
        await using var db = database.CreateDbContext();
        var chapters = await db.Chapters.Where(c => c.Course!.Slug == "csharp").OrderBy(c => c.Order).ToListAsync();

        var waiting = await tests.StartAsync(TestDatabase.UserId, chapters[0].Id);
        await FinishAsync(await tests.StartAsync(TestDatabase.UserId, chapters[1].Id));
        await FinishAsync(waiting);

        var statistics = await new StatisticsService(database).GetAsync(TestDatabase.UserId, "csharp");
        Assert.Equal([chapters[0].Title, chapters[1].Title], statistics.Tests.Select(t => t.ChapterTitle));
        Assert.Equal(statistics.Level, statistics.Tests[0].LevelAfter);

        async Task FinishAsync(TestSession session)
        {
            while (await tests.GetNextQuestionAsync(TestDatabase.UserId, session.Id) is { } question)
            {
                await tests.SubmitAnswerAsync(
                    TestDatabase.UserId, session.Id, question.Id, question.CorrectIndex, TimeSpan.FromSeconds(5));
            }
        }
    }

    [Fact]
    public async Task Tested_courses_start_with_the_newest_result()
    {
        using var database = await TestDatabase.CreateAsync();
        var statistics = new StatisticsService(database);
        Assert.Empty(await statistics.GetTestedCoursesAsync(TestDatabase.UserId));

        await AddTestAsync(database, "csharp", new DateTime(2026, 12, 20));
        await AddTestAsync(database, "python", new DateTime(2026, 12, 21));
        await AddTestAsync(database, "javascript", finishedAt: null);
        Assert.Equal(["python", "csharp"], await GetSlugsAsync());

        await AddTestAsync(database, "csharp", new DateTime(2026, 12, 22));
        Assert.Equal(["csharp", "python"], await GetSlugsAsync());

        async Task<IEnumerable<string>> GetSlugsAsync() =>
            (await statistics.GetTestedCoursesAsync(TestDatabase.UserId)).Select(c => c.Slug);
    }

    private static async Task AddTestAsync(TestDatabase database, string courseSlug, DateTime? finishedAt)
    {
        await using var db = database.CreateDbContext();
        var course = await db.Courses.SingleAsync(c => c.Slug == courseSlug);
        db.TestSessions.Add(new TestSession
        {
            UserId = TestDatabase.UserId,
            Chapter = new Chapter { Course = course, Slug = Guid.NewGuid().ToString(), Title = "Extra", Summary = "" },
            FinishedAt = finishedAt
        });
        await db.SaveChangesAsync();
    }
}
