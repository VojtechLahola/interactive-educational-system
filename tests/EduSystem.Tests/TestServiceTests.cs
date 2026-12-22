using EduSystem.Core.Adaptive;
using EduSystem.Core.Model;
using EduSystem.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace EduSystem.Tests;

public sealed class TestServiceTests : IAsyncLifetime
{
    private TestDatabase database = null!;
    private TestService service = null!;
    private int chapterId;

    public async Task InitializeAsync()
    {
        database = await TestDatabase.CreateAsync();
        service = new TestService(database, TimeProvider.System);
        chapterId = await GetChapterIdAsync("loops");
    }

    public Task DisposeAsync()
    {
        database.Dispose();
        return Task.CompletedTask;
    }

    [Fact]
    public async Task Correct_answers_finish_the_test_and_save_a_higher_level()
    {
        var result = await TakeTestAsync(isCorrect: true);

        Assert.Equal(TestService.QuestionsPerTest, result.Answers.Count);
        Assert.Equal(result.Answers.Count, result.Answers.Select(a => a.QuestionId).Distinct().Count());
        Assert.NotNull(result.FinishedAt);
        Assert.True(result.LevelAfter > result.LevelBefore);

        await using var db = database.CreateDbContext();
        Assert.Equal(result.LevelAfter, (await db.UserSkills.SingleAsync()).Level);
    }

    [Fact]
    public async Task Next_test_starts_from_the_saved_level()
    {
        var first = await TakeTestAsync(isCorrect: false);
        var second = await service.StartAsync(TestDatabase.UserId, chapterId);

        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal(first.LevelAfter, second.LevelBefore);
    }

    [Fact]
    public async Task Question_gets_harder_after_a_correct_answer_and_easier_after_a_wrong_one()
    {
        var session = await service.StartAsync(TestDatabase.UserId, chapterId);
        var first = await AnswerAsync(session, isCorrect: true);
        var second = await AnswerAsync(session, isCorrect: false);
        var third = await service.GetNextQuestionAsync(TestDatabase.UserId, session.Id);

        Assert.True(second.Difficulty > first.Difficulty);
        Assert.True(third!.Difficulty < second.Difficulty);
    }

    [Fact]
    public async Task Answers_from_earlier_tests_make_the_steps_smaller()
    {
        await TakeTestAsync(isCorrect: false);
        var session = await service.StartAsync(TestDatabase.UserId, chapterId);

        await AnswerAsync(session, isCorrect: false);

        var answer = (await service.GetResultAsync(TestDatabase.UserId, session.Id)).Answers.Single();
        var step = AdaptiveEngine.Step(TestService.QuestionsPerTest);
        Assert.Equal(session.LevelBefore - step * answer.ExpectedChance, answer.LevelAfter, 5);
    }

    [Fact]
    public async Task Unfinished_test_continues_where_it_stopped()
    {
        var session = await service.StartAsync(TestDatabase.UserId, chapterId);
        await AnswerAsync(session, isCorrect: true);

        var resumed = await service.StartAsync(TestDatabase.UserId, chapterId);

        Assert.Equal(session.Id, resumed.Id);
    }

    [Fact]
    public async Task Unfinished_test_keeps_the_level_gained_in_another_chapter()
    {
        var waiting = await service.StartAsync(TestDatabase.UserId, chapterId);
        await AnswerAsync(waiting, isCorrect: true);
        var gained = (await service.GetResultAsync(TestDatabase.UserId, waiting.Id)).LevelAfter;

        var other = await TakeTestAsync(isCorrect: true, await GetChapterIdAsync("basics"));
        var resumed = await service.StartAsync(TestDatabase.UserId, chapterId);

        Assert.Equal(waiting.Id, resumed.Id);
        Assert.Equal(other.LevelAfter, resumed.LevelBefore, 5);
        Assert.Equal(other.LevelAfter + gained, resumed.LevelAfter, 5);
    }

    [Fact]
    public async Task Tests_open_at_the_same_time_both_change_the_level()
    {
        var first = await service.StartAsync(TestDatabase.UserId, chapterId);
        var other = await TakeTestAsync(isCorrect: true, await GetChapterIdAsync("basics"));
        while (await service.GetNextQuestionAsync(TestDatabase.UserId, first.Id) is not null)
        {
            await AnswerAsync(first, isCorrect: true);
        }

        await using var db = database.CreateDbContext();
        Assert.True((await db.UserSkills.SingleAsync()).Level > other.LevelAfter);
    }

    [Fact]
    public async Task Same_question_cannot_be_answered_twice()
    {
        var session = await service.StartAsync(TestDatabase.UserId, chapterId);
        var question = await AnswerAsync(session, isCorrect: true);

        Assert.Null(await service.SubmitAnswerAsync(
            TestDatabase.UserId, session.Id, question.Id, 0, TimeSpan.FromSeconds(5)));
        Assert.Single((await service.GetResultAsync(TestDatabase.UserId, session.Id)).Answers);
    }

    [Fact]
    public async Task User_cannot_open_the_test_of_someone_else()
    {
        var session = await service.StartAsync(TestDatabase.UserId, chapterId);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.GetNextQuestionAsync("another-user", session.Id));
    }

    [Theory]
    [InlineData(true, ChapterStatus.Finished)]
    [InlineData(false, ChapterStatus.Open)]
    public async Task Chapter_is_finished_only_after_a_passed_test(bool isCorrect, ChapterStatus expected)
    {
        await TakeTestAsync(isCorrect);

        var chapters = await new CourseService(database).GetChaptersAsync("csharp", TestDatabase.UserId);

        Assert.Equal(expected, chapters.Single(c => c.Chapter.Id == chapterId).Status);
    }

    private async Task<int> GetChapterIdAsync(string slug)
    {
        await using var db = database.CreateDbContext();
        return await db.Chapters
            .Where(c => c.Course!.Slug == "csharp" && c.Slug == slug)
            .Select(c => c.Id)
            .SingleAsync();
    }

    private async Task<TestSession> TakeTestAsync(bool isCorrect, int? otherChapterId = null)
    {
        var session = await service.StartAsync(TestDatabase.UserId, otherChapterId ?? chapterId);
        for (var i = 0; i < TestService.QuestionsPerTest; i++)
        {
            await AnswerAsync(session, isCorrect);
        }

        Assert.Null(await service.GetNextQuestionAsync(TestDatabase.UserId, session.Id));
        return await service.GetResultAsync(TestDatabase.UserId, session.Id);
    }

    private async Task<Question> AnswerAsync(TestSession session, bool isCorrect)
    {
        var question = (await service.GetNextQuestionAsync(TestDatabase.UserId, session.Id))!;
        var index = isCorrect ? question.CorrectIndex : (question.CorrectIndex + 1) % question.Options.Count;
        await service.SubmitAnswerAsync(
            TestDatabase.UserId, session.Id, question.Id, index, TimeSpan.FromSeconds(10));
        return question;
    }
}
