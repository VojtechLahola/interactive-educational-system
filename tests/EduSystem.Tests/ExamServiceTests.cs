using EduSystem.Core.Exams;
using EduSystem.Core.Model;
using EduSystem.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace EduSystem.Tests;

public sealed class ExamServiceTests : IAsyncLifetime
{
    private const string Course = "csharp";
    private static readonly DateTime Start = new(2026, 12, 22, 18, 0, 0, DateTimeKind.Utc);

    private readonly FakeTime time = new() { Now = Start };
    private TestDatabase database = null!;
    private ExamService service = null!;

    public async Task InitializeAsync()
    {
        database = await TestDatabase.CreateAsync();
        service = new ExamService(database, new CourseService(database), time);
    }

    public Task DisposeAsync()
    {
        database.Dispose();
        return Task.CompletedTask;
    }

    [Fact]
    public async Task Exam_stays_locked_until_every_chapter_is_finished()
    {
        await PassChaptersAsync(skip: 1);
        await service.StartAsync(TestDatabase.UserId, Course);

        var overview = await GetOverviewAsync();

        Assert.Equal((ExamStatus.Locked, 5, 6), (overview.Status, overview.FinishedChapters, overview.ChapterCount));
        Assert.Null(overview.Latest);
    }

    [Fact]
    public async Task Unknown_course_has_no_exam() =>
        Assert.Equal(ExamStatus.Locked, (await service.GetOverviewAsync(TestDatabase.UserId, "cobol")).Status);

    [Fact]
    public async Task Started_exam_keeps_its_questions_and_answers()
    {
        var exam = await StartExamAsync();
        await AnswerRightAsync(exam, count: 1);
        time.Now = Start.AddMinutes(10);
        await service.StartAsync(TestDatabase.UserId, Course);

        var overview = await GetOverviewAsync();

        Assert.Equal(ExamStatus.InProgress, overview.Status);
        Assert.Equal((exam.Id, Start), (overview.Latest!.Id, overview.Latest.StartedAt));
        Assert.Equal(20, overview.Latest.Answers.Count);
        Assert.Equal(exam.Answers.Select(a => a.QuestionId), overview.Latest.Answers.Select(a => a.QuestionId));
        Assert.Equal(1, overview.Latest.Answers.Count(a => a.SelectedIndex is not null));
    }

    [Fact]
    public async Task Answer_can_be_changed_until_the_exam_is_handed_in()
    {
        var exam = await StartExamAsync();
        var question = exam.Answers[0].Question!;

        Assert.True(await service.AnswerAsync(TestDatabase.UserId, exam.Id, question.Id, 1));
        Assert.True(await service.AnswerAsync(TestDatabase.UserId, exam.Id, question.Id, 2));
        await service.FinishAsync(TestDatabase.UserId, exam.Id);
        Assert.False(await service.AnswerAsync(TestDatabase.UserId, exam.Id, question.Id, 3));

        Assert.Equal(2, (await GetOverviewAsync()).Latest!.Answers[0].SelectedIndex);
    }

    [Fact]
    public async Task Fourteen_right_answers_pass_and_close_the_exam_for_good()
    {
        var exam = await StartExamAsync();
        await AnswerRightAsync(exam, count: 14);
        await service.FinishAsync(TestDatabase.UserId, exam.Id);
        time.Now = Start.AddDays(3);
        await service.StartAsync(TestDatabase.UserId, Course);

        var overview = await GetOverviewAsync();

        Assert.Equal((ExamStatus.Passed, exam.Id), (overview.Status, overview.Latest!.Id));
    }

    [Fact]
    public async Task Failed_exam_can_be_repeated_on_the_next_day()
    {
        var exam = await StartExamAsync();
        await AnswerRightAsync(exam, count: 13);
        await service.FinishAsync(TestDatabase.UserId, exam.Id);

        time.Now = Start.Date.AddDays(1).AddSeconds(-1);
        await service.StartAsync(TestDatabase.UserId, Course);
        Assert.Equal(ExamStatus.Failed, (await GetOverviewAsync()).Status);

        time.Now = Start.Date.AddDays(1);
        Assert.Equal(ExamStatus.Ready, (await GetOverviewAsync()).Status);
        await service.StartAsync(TestDatabase.UserId, Course);
        var overview = await GetOverviewAsync();
        Assert.Equal(ExamStatus.InProgress, overview.Status);
        Assert.NotEqual(exam.Id, overview.Latest!.Id);
    }

    [Fact]
    public async Task Answer_after_the_limit_is_refused()
    {
        var exam = await StartExamAsync();
        var question = exam.Answers[0].Question!;

        time.Now = Start.AddMinutes(30).AddSeconds(-1);
        Assert.True(await service.AnswerAsync(TestDatabase.UserId, exam.Id, question.Id, 1));

        time.Now = Start.AddMinutes(30);
        Assert.False(await service.AnswerAsync(TestDatabase.UserId, exam.Id, question.Id, 2));
        Assert.Equal(1, (await GetOverviewAsync()).Latest!.Answers[0].SelectedIndex);
    }

    [Fact]
    public async Task Abandoned_exam_ends_at_its_time_limit()
    {
        var exam = await StartExamAsync();
        await AnswerRightAsync(exam, count: 5);
        time.Now = Start.AddHours(1);

        var overview = await GetOverviewAsync();

        Assert.Equal(ExamStatus.Failed, overview.Status);
        Assert.Equal(Start.AddMinutes(30), overview.Latest!.FinishedAt);
        Assert.Equal(5, ExamScore.Calculate(overview.Latest).Correct);
    }

    [Fact]
    public async Task Wrong_and_unanswered_questions_go_to_the_first_box()
    {
        var exam = await StartExamAsync();
        await AnswerRightAsync(exam, count: 15);
        var wrong = exam.Answers[15].Question!;
        await service.AnswerAsync(TestDatabase.UserId, exam.Id, wrong.Id, WrongOption(wrong));
        await service.FinishAsync(TestDatabase.UserId, exam.Id);

        await using var db = database.CreateDbContext();
        var items = await db.ReviewItems.ToListAsync();
        Assert.Equal(exam.Answers.Skip(15).Select(a => a.QuestionId).Order(), items.Select(i => i.QuestionId).Order());
        Assert.All(items, i => Assert.Equal((1, Start.Date.AddDays(1)), (i.Box, i.DueAt)));
        Assert.Empty(await db.UserSkills.ToListAsync());
    }

    [Fact]
    public async Task Answered_questions_count_for_the_day_and_a_passed_exam_is_an_achievement()
    {
        var activity = new ActivityService(database, time);
        var exam = await StartExamAsync();
        await AnswerRightAsync(exam, count: 15);

        Assert.Equal(15, (await activity.GetAsync(TestDatabase.UserId)).AnswersOn(DateOnly.FromDateTime(Start)));
        Assert.False(await HasAchievementAsync());

        await service.FinishAsync(TestDatabase.UserId, exam.Id);
        Assert.True(await HasAchievementAsync());

        async Task<bool> HasAchievementAsync() =>
            (await activity.GetAchievementsAsync(TestDatabase.UserId)).Single(a => a.Name == "Final exam").IsEarned;
    }

    [Fact]
    public async Task Certificate_is_only_for_the_owner_of_a_passed_exam()
    {
        var exam = await StartExamAsync();
        await AnswerRightAsync(exam, count: 20);
        Assert.Null(await service.GetCertificateAsync(TestDatabase.UserId, exam.Id));

        await service.FinishAsync(TestDatabase.UserId, exam.Id);

        var certificate = await service.GetCertificateAsync(TestDatabase.UserId, exam.Id);
        Assert.Equal((Start, 100), (certificate!.PassedAt, certificate.Score.Percent));
        Assert.Null(await service.GetCertificateAsync("another-user", exam.Id));
    }

    [Fact]
    public async Task Failed_exam_has_no_certificate()
    {
        var exam = await StartExamAsync();
        await service.FinishAsync(TestDatabase.UserId, exam.Id);

        Assert.Null(await service.GetCertificateAsync(TestDatabase.UserId, exam.Id));
    }

    [Fact]
    public async Task User_cannot_touch_the_exam_of_someone_else()
    {
        var exam = await StartExamAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.AnswerAsync("another-user", exam.Id, exam.Answers[0].QuestionId, 0));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.FinishAsync("another-user", exam.Id));
    }

    private Task<ExamOverview> GetOverviewAsync() => service.GetOverviewAsync(TestDatabase.UserId, Course);

    private async Task<Exam> StartExamAsync()
    {
        await PassChaptersAsync();
        await service.StartAsync(TestDatabase.UserId, Course);
        return (await GetOverviewAsync()).Latest!;
    }

    private async Task AnswerRightAsync(Exam exam, int count)
    {
        foreach (var question in exam.Answers.Take(count).Select(a => a.Question!))
        {
            Assert.True(await service.AnswerAsync(TestDatabase.UserId, exam.Id, question.Id, question.CorrectIndex));
        }
    }

    private static int WrongOption(Question question) => (question.CorrectIndex + 1) % question.Options.Count;

    private async Task PassChaptersAsync(int skip = 0)
    {
        await using var db = database.CreateDbContext();
        var chapters = await db.Chapters.Where(c => c.Course!.Slug == Course).OrderBy(c => c.Order).Skip(skip).ToListAsync();
        var yesterday = Start.AddDays(-1);
        db.TestSessions.AddRange(chapters.Select(c => new TestSession
        {
            UserId = TestDatabase.UserId,
            ChapterId = c.Id,
            StartedAt = yesterday,
            FinishedAt = yesterday
        }));
        await db.SaveChangesAsync();
    }

    private sealed class FakeTime : TimeProvider
    {
        public DateTime Now { get; set; }

        public override DateTimeOffset GetUtcNow() => new(DateTime.SpecifyKind(Now, DateTimeKind.Utc));
    }
}
