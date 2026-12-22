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

    private static async Task AddTestAsync(TestDatabase database, DateTime finishedAt, int correct, int wrong)
    {
        await using var db = database.CreateDbContext();
        var questions = await db.Questions
            .Where(q => q.Chapter!.Slug == "basics")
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
