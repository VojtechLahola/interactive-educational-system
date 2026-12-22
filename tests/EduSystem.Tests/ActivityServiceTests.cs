using EduSystem.Core.Activity;
using EduSystem.Core.Model;
using EduSystem.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace EduSystem.Tests;

public class ActivityServiceTests
{
    private readonly FakeTime time = new(new DateTime(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc));

    [Fact]
    public async Task New_user_has_no_activity()
    {
        using var database = await TestDatabase.CreateAsync();

        var activity = await new ActivityService(database, time).GetAsync(TestDatabase.UserId);

        Assert.Equal(new DateOnly(2026, 12, 22), activity.Today);
        Assert.Equal(new Streak(0, 0, false), activity.Streak);
        Assert.Empty(activity.AnswersByDay);
    }

    [Fact]
    public async Task Adds_test_and_practice_answers_of_one_day()
    {
        using var database = await TestDatabase.CreateAsync();
        await AddTestAsync(database, time.Now, correct: 4, wrong: 2);
        await AddPracticeAsync(database, time.Now.AddHours(-3), isCorrect: true);
        await AddPracticeAsync(database, time.Now.AddDays(-1), isCorrect: false);

        var activity = await new ActivityService(database, time).GetAsync(TestDatabase.UserId);

        Assert.Equal(7, activity.AnswersOn(new DateOnly(2026, 12, 22)));
        Assert.Equal(1, activity.AnswersOn(new DateOnly(2026, 12, 21)));
        Assert.Equal(8, activity.TotalAnswers);
        Assert.Equal(2, activity.Streak.Current);
    }

    [Fact]
    public async Task Ignores_answers_of_other_users()
    {
        using var database = await TestDatabase.CreateAsync();
        await AddTestAsync(database, time.Now, correct: 6, wrong: 0);
        await AddPracticeAsync(database, time.Now, isCorrect: true);

        var activity = await new ActivityService(database, time).GetAsync("somebody-else");

        Assert.Equal(0, activity.TotalAnswers);
    }

    [Fact]
    public async Task Day_changes_at_midnight_utc()
    {
        using var database = await TestDatabase.CreateAsync();
        var service = new ActivityService(database, time);
        await AddPracticeAsync(database, new DateTime(2026, 12, 22, 23, 59, 59), isCorrect: true);

        time.Now = new DateTime(2026, 12, 22, 23, 59, 59, DateTimeKind.Utc);
        Assert.Equal(new Streak(1, 1, true), (await service.GetAsync(TestDatabase.UserId)).Streak);

        time.Now = new DateTime(2026, 12, 23, 0, 0, 0, DateTimeKind.Utc);
        Assert.Equal(new Streak(1, 1, false), (await service.GetAsync(TestDatabase.UserId)).Streak);

        time.Now = new DateTime(2026, 12, 24, 0, 0, 0, DateTimeKind.Utc);
        Assert.Equal(new Streak(0, 1, false), (await service.GetAsync(TestDatabase.UserId)).Streak);
    }

    [Fact]
    public async Task New_user_has_no_achievements()
    {
        using var database = await TestDatabase.CreateAsync();

        var achievements = await new ActivityService(database, time).GetAchievementsAsync(TestDatabase.UserId);

        Assert.Equal(8, achievements.Count);
        Assert.DoesNotContain(achievements, a => a.IsEarned);
        Assert.Equal("0 of 100 questions", achievements[^1].Condition);
    }

    [Fact]
    public async Task Reading_every_lesson_of_a_chapter_earns_the_chapter()
    {
        using var database = await TestDatabase.CreateAsync();
        await using var db = database.CreateDbContext();
        var lessonIds = await db.Lessons.Where(l => l.Chapter!.Slug == "basics" && l.Chapter.Course!.Slug == "csharp").Select(l => l.Id).ToListAsync();

        await ReadAsync(database, lessonIds.SkipLast(1));
        Assert.Equal(["First lesson"], await GetEarnedAsync(database));

        await ReadAsync(database, lessonIds.TakeLast(1));
        Assert.Equal(["First lesson", "Whole chapter"], await GetEarnedAsync(database));
    }

    [Fact]
    public async Task Only_a_test_without_mistakes_is_perfect()
    {
        using var database = await TestDatabase.CreateAsync();

        await AddTestAsync(database, time.Now, correct: 5, wrong: 1);
        Assert.Equal(["First test"], await GetEarnedAsync(database));

        await AddTestAsync(database, time.Now, correct: 6, wrong: 0);
        Assert.Equal(["First test", "Perfect test"], await GetEarnedAsync(database));
    }

    [Fact]
    public async Task Second_chance_needs_a_right_practice_answer()
    {
        using var database = await TestDatabase.CreateAsync();

        await AddPracticeAsync(database, time.Now, isCorrect: false);
        Assert.Empty(await GetEarnedAsync(database));

        await AddPracticeAsync(database, time.Now, isCorrect: true);
        Assert.Equal(["Second chance"], await GetEarnedAsync(database));
    }

    [Fact]
    public async Task Streak_achievement_stays_after_the_streak_is_lost()
    {
        using var database = await TestDatabase.CreateAsync();
        for (var day = 20; day < 27; day++)
        {
            await AddPracticeAsync(database, time.Now.AddDays(-day), isCorrect: false);
        }

        Assert.Equal(["Three days", "Full week"], await GetEarnedAsync(database));
    }

    [Fact]
    public async Task Hundred_answers_counts_tests_and_practice()
    {
        using var database = await TestDatabase.CreateAsync();
        await AddTestAsync(database, time.Now, correct: 5, wrong: 1);
        for (var i = 0; i < 93; i++)
        {
            await AddPracticeAsync(database, time.Now, isCorrect: false);
        }

        Assert.DoesNotContain("Hundred answers", await GetEarnedAsync(database));

        await AddPracticeAsync(database, time.Now, isCorrect: false);
        Assert.Contains("Hundred answers", await GetEarnedAsync(database));
    }

    private async Task<List<string>> GetEarnedAsync(TestDatabase database) =>
        (await new ActivityService(database, time).GetAchievementsAsync(TestDatabase.UserId))
            .Where(a => a.IsEarned)
            .Select(a => a.Name)
            .ToList();

    private async Task ReadAsync(TestDatabase database, IEnumerable<int> lessonIds)
    {
        await using var db = database.CreateDbContext();
        db.LessonReads.AddRange(lessonIds.Select(id => new LessonRead
        {
            UserId = TestDatabase.UserId,
            LessonId = id,
            ReadAt = time.Now
        }));
        await db.SaveChangesAsync();
    }

    private static async Task AddTestAsync(TestDatabase database, DateTime finishedAt, int correct, int wrong)
    {
        await using var db = database.CreateDbContext();
        var questions = await db.Questions
            .Where(q => q.Chapter!.Slug == "basics" && q.Chapter.Course!.Slug == "csharp")
            .Take(correct + wrong)
            .ToListAsync();
        db.TestSessions.Add(new TestSession
        {
            UserId = TestDatabase.UserId,
            ChapterId = questions[0].ChapterId,
            StartedAt = finishedAt,
            FinishedAt = finishedAt,
            Answers = questions
                .Select((q, i) => new Answer { QuestionId = q.Id, IsCorrect = i < correct, AnsweredAt = finishedAt })
                .ToList()
        });
        await db.SaveChangesAsync();
    }

    private static async Task AddPracticeAsync(TestDatabase database, DateTime answeredAt, bool isCorrect)
    {
        await using var db = database.CreateDbContext();
        db.ReviewAnswers.Add(new ReviewAnswer
        {
            UserId = TestDatabase.UserId,
            QuestionId = await db.Questions.Select(q => q.Id).FirstAsync(),
            IsCorrect = isCorrect,
            AnsweredAt = answeredAt
        });
        await db.SaveChangesAsync();
    }

    private sealed class FakeTime(DateTime now) : TimeProvider
    {
        public DateTime Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
