using EduSystem.Core.Model;
using EduSystem.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace EduSystem.Tests;

public sealed class PracticeServiceTests : IAsyncLifetime
{
    private static readonly DateTime Today = new(2026, 12, 22, 0, 0, 0, DateTimeKind.Utc);

    private readonly FakeTime time = new() { Now = Today.AddHours(18) };
    private TestDatabase database = null!;
    private PracticeService practice = null!;
    private TestService tests = null!;

    public async Task InitializeAsync()
    {
        database = await TestDatabase.CreateAsync();
        practice = new PracticeService(database, time);
        tests = new TestService(database, time);
    }

    public Task DisposeAsync()
    {
        database.Dispose();
        return Task.CompletedTask;
    }

    [Fact]
    public async Task Wrong_test_answer_is_ready_on_the_next_day()
    {
        var question = await AnswerInTestAsync(isCorrect: false);

        Assert.Empty(await practice.GetReadyQuestionsAsync(TestDatabase.UserId));

        time.Now = Today.AddDays(1);
        var ready = Assert.Single(await practice.GetReadyQuestionsAsync(TestDatabase.UserId));
        Assert.Equal(question.Id, ready.Id);
        Assert.NotNull(ready.Lesson?.Source);
        Assert.NotNull(ready.Chapter?.Course);
    }

    [Fact]
    public async Task Correct_test_answer_does_not_plan_a_review()
    {
        await AnswerInTestAsync(isCorrect: true);

        Assert.Empty(await GetItemsAsync());
    }

    [Fact]
    public async Task Wrong_test_answer_returns_a_planned_question_to_the_first_box()
    {
        var session = await StartTestAsync();
        var question = (await tests.GetNextQuestionAsync(TestDatabase.UserId, session.Id))!;
        await PlanAsync(question, box: 3, dueAt: Today.AddDays(5));

        await AnswerAsync(session, question, isCorrect: false);

        var item = Assert.Single(await GetItemsAsync());
        Assert.Equal((1, Today.AddDays(1)), (item.Box, item.DueAt));
    }

    [Fact]
    public async Task Correct_test_answer_keeps_a_planned_question_in_its_box()
    {
        var session = await StartTestAsync();
        var question = (await tests.GetNextQuestionAsync(TestDatabase.UserId, session.Id))!;
        await PlanAsync(question, box: 3, dueAt: Today.AddDays(5));

        await AnswerAsync(session, question, isCorrect: true);

        var item = Assert.Single(await GetItemsAsync());
        Assert.Equal((3, Today.AddDays(5)), (item.Box, item.DueAt));
    }

    [Fact]
    public async Task Correct_answers_lead_through_all_boxes_until_the_question_is_learned()
    {
        var question = (await GetQuestionsAsync(1))[0];
        await PlanAsync(question, box: 1, dueAt: Today);

        foreach (var (box, days) in new[] { (2, 3), (3, 7), (4, 14) })
        {
            var outcome = await SubmitAsync(question, isCorrect: true);

            Assert.Equal(new PracticeOutcome(true, box), outcome);
            var item = Assert.Single(await GetItemsAsync());
            Assert.Equal((box, time.Now.Date.AddDays(days)), (item.Box, item.DueAt));
            time.Now = item.DueAt;
        }

        Assert.Equal(new PracticeOutcome(true, null), await SubmitAsync(question, isCorrect: true));
        Assert.Empty(await GetItemsAsync());
        Assert.Equal(4, (await GetAnswersAsync()).Count);
    }

    [Fact]
    public async Task Wrong_answer_is_saved_and_returns_to_the_first_box()
    {
        var question = (await GetQuestionsAsync(1))[0];
        await PlanAsync(question, box: 4, dueAt: Today);

        Assert.Equal(new PracticeOutcome(false, 1), await SubmitAsync(question, isCorrect: false));

        var item = Assert.Single(await GetItemsAsync());
        Assert.Equal((1, Today.AddDays(1)), (item.Box, item.DueAt));
        var answer = Assert.Single(await GetAnswersAsync());
        Assert.False(answer.IsCorrect);
        Assert.Equal(time.Now, answer.AnsweredAt);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(1, false)]
    [InlineData(4, true)]
    public async Task Second_submit_is_ignored(int box, bool isCorrect)
    {
        var question = (await GetQuestionsAsync(1))[0];
        await PlanAsync(question, box, dueAt: Today);
        await SubmitAsync(question, isCorrect);
        var saved = (await GetItemsAsync()).ConvertAll(i => (i.Box, i.DueAt));

        Assert.Null(await SubmitAsync(question, isCorrect: true));

        Assert.Equal(saved, (await GetItemsAsync()).ConvertAll(i => (i.Box, i.DueAt)));
        Assert.Single(await GetAnswersAsync());
    }

    [Fact]
    public async Task Question_that_is_not_due_yet_is_ignored()
    {
        var question = (await GetQuestionsAsync(1))[0];
        await PlanAsync(question, box: 1, dueAt: Today.AddDays(1));

        Assert.Null(await SubmitAsync(question, isCorrect: true));
        Assert.Empty(await GetAnswersAsync());
    }

    [Fact]
    public async Task Questions_of_someone_else_stay_hidden_and_cannot_be_answered()
    {
        var question = (await GetQuestionsAsync(1))[0];
        await PlanAsync(question, box: 1, dueAt: Today);

        Assert.Empty(await practice.GetReadyQuestionsAsync("another-user"));
        Assert.Equal(0, (await practice.GetOverviewAsync("another-user")).Ready);
        Assert.Null(await practice.SubmitAnswerAsync("another-user", question.Id, question.CorrectIndex));
        Assert.Equal(1, Assert.Single(await GetItemsAsync()).Box);
    }

    [Fact]
    public async Task Round_has_ten_questions_with_the_oldest_first()
    {
        var questions = await GetQuestionsAsync(12);
        for (var i = 0; i < questions.Count; i++)
        {
            await PlanAsync(questions[i], box: 1, dueAt: Today.AddDays(-i));
        }

        var ready = await practice.GetReadyQuestionsAsync(TestDatabase.UserId);

        Assert.Equal(questions.AsEnumerable().Reverse().Take(10).Select(q => q.Id), ready.Select(q => q.Id));
        Assert.Equal(12, (await practice.GetOverviewAsync(TestDatabase.UserId)).Ready);
    }

    [Fact]
    public async Task Overview_counts_the_planned_questions_by_day()
    {
        var questions = await GetQuestionsAsync(4);
        await PlanAsync(questions[0], box: 1, dueAt: Today);
        await PlanAsync(questions[1], box: 3, dueAt: Today.AddDays(4));
        await PlanAsync(questions[2], box: 1, dueAt: Today.AddDays(1));
        await PlanAsync(questions[3], box: 1, dueAt: Today.AddDays(1));

        var overview = await practice.GetOverviewAsync(TestDatabase.UserId);

        Assert.Equal(1, overview.Ready);
        Assert.Equal(
            [new PlannedDay(new DateOnly(2026, 12, 23), 2), new PlannedDay(new DateOnly(2026, 12, 26), 1)],
            overview.Planned);
    }

    private async Task<TestSession> StartTestAsync()
    {
        await using var db = database.CreateDbContext();
        var chapterId = await db.Chapters.Where(c => c.Slug == "loops" && c.Course!.Slug == "csharp").Select(c => c.Id).SingleAsync();
        return await tests.StartAsync(TestDatabase.UserId, chapterId);
    }

    private async Task<Question> AnswerInTestAsync(bool isCorrect)
    {
        var session = await StartTestAsync();
        var question = (await tests.GetNextQuestionAsync(TestDatabase.UserId, session.Id))!;
        await AnswerAsync(session, question, isCorrect);
        return question;
    }

    private Task AnswerAsync(TestSession session, Question question, bool isCorrect) =>
        tests.SubmitAnswerAsync(
            TestDatabase.UserId, session.Id, question.Id, OptionFor(question, isCorrect), TimeSpan.FromSeconds(10));

    private Task<PracticeOutcome?> SubmitAsync(Question question, bool isCorrect) =>
        practice.SubmitAnswerAsync(TestDatabase.UserId, question.Id, OptionFor(question, isCorrect));

    private static int OptionFor(Question question, bool isCorrect) =>
        isCorrect ? question.CorrectIndex : (question.CorrectIndex + 1) % question.Options.Count;

    private async Task PlanAsync(Question question, int box, DateTime dueAt)
    {
        await using var db = database.CreateDbContext();
        db.ReviewItems.Add(new ReviewItem
        {
            UserId = TestDatabase.UserId, QuestionId = question.Id, Box = box, DueAt = dueAt
        });
        await db.SaveChangesAsync();
    }

    private async Task<List<Question>> GetQuestionsAsync(int count)
    {
        await using var db = database.CreateDbContext();
        return await db.Questions.OrderBy(q => q.Id).Take(count).ToListAsync();
    }

    private async Task<List<ReviewItem>> GetItemsAsync()
    {
        await using var db = database.CreateDbContext();
        return await db.ReviewItems.ToListAsync();
    }

    private async Task<List<ReviewAnswer>> GetAnswersAsync()
    {
        await using var db = database.CreateDbContext();
        return await db.ReviewAnswers.ToListAsync();
    }

    private sealed class FakeTime : TimeProvider
    {
        public DateTime Now { get; set; }

        public override DateTimeOffset GetUtcNow() => new(DateTime.SpecifyKind(Now, DateTimeKind.Utc));
    }
}
