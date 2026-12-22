using EduSystem.Core.Adaptive;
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
}
