using System.Globalization;
using EduSystem.Core.Model;
using EduSystem.Web.Data;
using EduSystem.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace EduSystem.Tests;

public class TeacherServiceTests
{
    private const string Key = "csharp-basics-ends-statement";
    private const int CorrectIndex = 1;

    [Fact]
    public async Task New_course_has_no_results()
    {
        using var database = await TestDatabase.CreateAsync();

        var report = await new TeacherService(database).GetReportAsync("csharp");

        Assert.Equal(0, report.Students);
        Assert.Null(report.Averages);
        Assert.Empty(report.Groups);
        Assert.All(report.Questions, q => Assert.Equal(0, q.Answers));
    }

    [Fact]
    public async Task Counts_students_and_finished_tests_of_one_course()
    {
        using var database = await TestDatabase.CreateAsync();
        await AddAnswersAsync(database, students: 4, tests: 2, wrong: 4, chance: 0.75);
        var service = new TeacherService(database);

        var report = await service.GetReportAsync("csharp");

        Assert.Equal(4, report.Students);
        Assert.Equal(8, report.FinishedTests);
        Assert.Equal(0.5, report.Averages!.Correct, 6);
        Assert.Equal(0.75, report.Averages.Expected, 6);
        Assert.Equal(0, (await service.GetReportAsync("python")).Students);
    }

    [Fact]
    public async Task Results_are_hidden_with_fewer_than_three_students()
    {
        using var database = await TestDatabase.CreateAsync();
        await AddAnswersAsync(database, students: 2, tests: 6, wrong: 3, chance: 0.75);
        var service = new TeacherService(database);

        var report = await service.GetReportAsync("csharp");
        Assert.Null(report.Averages);
        Assert.Empty(report.Groups);
        Assert.Null(report.Questions.Single(q => q.Question.Key == Key).Result);
        Assert.Null((await service.GetQuestionAsync(Key))!.Result);

        await AddAnswersAsync(database, students: 1, tests: 1, wrong: 0, chance: 0.75);
        Assert.NotNull((await service.GetQuestionAsync(Key))!.Result);
    }

    [Fact]
    public async Task Groups_answers_by_ten_points_and_leaves_out_small_groups()
    {
        using var database = await TestDatabase.CreateAsync();
        await AddAnswersAsync(database, students: 5, tests: 1, wrong: 1, chance: 0.7);
        await AddAnswersAsync(database, students: 5, tests: 1, wrong: 2, chance: 0.799);
        await AddAnswersAsync(database, students: 5, tests: 1, wrong: 0, chance: 1);
        await AddAnswersAsync(database, students: 4, tests: 1, wrong: 0, chance: 0.5);

        var groups = (await new TeacherService(database).GetReportAsync("csharp")).Groups;

        Assert.Equal([(70, 10), (90, 5)], groups.Select(g => (g.From, g.Answers)));
        Assert.Equal(0.7495, groups[0].Expected, 6);
        Assert.Equal(0.7, groups[0].Correct, 6);
    }

    [Theory]
    [InlineData(10, 4, 0.75, Verdict.Harder)]
    [InlineData(10, 1, 0.75, Verdict.Easier)]
    [InlineData(10, 3, 0.75, Verdict.AsExpected)]
    [InlineData(9, 9, 0.75, Verdict.AsExpected)]
    public async Task Marks_a_question_only_with_enough_answers_and_a_large_difference(
        int answers, int wrong, double chance, Verdict expected)
    {
        using var database = await TestDatabase.CreateAsync();
        await AddAnswersAsync(database, answers, tests: 1, wrong, chance);

        var question = await new TeacherService(database).GetQuestionAsync(Key);

        Assert.Equal(expected, question!.Result!.Verdict);
    }

    [Fact]
    public async Task Finds_the_most_chosen_wrong_option()
    {
        using var database = await TestDatabase.CreateAsync();
        var service = new TeacherService(database);
        await AddAnswersAsync(database, students: 4, tests: 1, wrong: 0, chance: 0.75);
        Assert.Null((await service.GetQuestionAsync(Key))!.Result!.TopWrongOption);

        await AddAnswersAsync(database, students: 1, tests: 1, wrong: 1, chance: 0.75, wrongIndex: 0);
        await AddAnswersAsync(database, students: 2, tests: 1, wrong: 2, chance: 0.75, wrongIndex: 3);

        var result = (await service.GetQuestionAsync(Key))!.Result!;
        Assert.Equal(3, result.TopWrongOption);
        Assert.Equal([1, 4, 0, 2], result.Chosen);
    }

    [Fact]
    public async Task Unknown_question_is_not_found()
    {
        using var database = await TestDatabase.CreateAsync();

        Assert.Null(await new TeacherService(database).GetQuestionAsync("nothing"));
    }

    [Fact]
    public void Hidden_questions_stay_last_when_sorting_by_result()
    {
        QuestionReport[] questions = [Report("hidden", null), Report("low", 0.2), Report("high", 0.9)];

        Assert.Equal(["low", "high", "hidden"], Sort(descending: false));
        Assert.Equal(["high", "low", "hidden"], Sort(descending: true));

        IEnumerable<string> Sort(bool descending) =>
            TeacherService.Sort(questions, QuestionOrder.Correct, descending).Select(q => q.Question.Key);
    }

    [Fact]
    public async Task Export_has_no_personal_data_and_new_numbers_each_time()
    {
        using var database = await TestDatabase.CreateAsync();
        await AddAnswersAsync(database, students: 2, tests: 2, wrong: 1, chance: 0.7512);
        var export = new AnswerExport(database);

        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("cs-CZ");
        var first = await export.CreateCsvAsync();
        var second = await export.CreateCsvAsync();
        CultureInfo.CurrentCulture = culture;

        var rows = Rows(first);
        Assert.Equal(4, rows.Count);
        Assert.Contains(rows, r => r.EndsWith($",{Key},csharp,basics,-1.8,0.751,0,12.5,2026-12-22"));
        Assert.Equal(2, Students(rows).Count);
        Assert.Empty(Students(rows).Intersect(Students(Rows(second))));
        Assert.DoesNotContain("@", first);
        await using var db = database.CreateDbContext();
        Assert.All(await db.Users.Select(u => u.Id).ToListAsync(), id => Assert.DoesNotContain(id, first));

        static List<string> Rows(string csv) =>
            csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries).Skip(1).ToList();
        static HashSet<string> Students(List<string> rows) => rows.Select(r => r.Split(',')[0]).ToHashSet();
    }

    [Theory]
    [InlineData("basics", "basics")]
    [InlineData("=1+1", "'=1+1")]
    [InlineData(" @SUM(A1)", "' @SUM(A1)")]
    [InlineData("-2,\"a\"", "\"'-2,\"\"a\"\"\"")]
    public void Export_text_cannot_become_a_formula(string value, string expected)
    {
        Assert.Equal(expected, AnswerExport.Text(value));
    }

    private static QuestionReport Report(string key, double? correct) => new(
        new Question { Key = key, Text = key, Explanation = "" },
        Answers: 10,
        correct is null ? null : new QuestionResult(new AnswerAverages(correct.Value, 0.5, 10), [], null, Verdict.AsExpected));

    private static async Task AddAnswersAsync(
        TestDatabase database, int students, int tests, int wrong, double chance, int wrongIndex = 0)
    {
        await using var db = database.CreateDbContext();
        var question = await db.Questions.SingleAsync(q => q.Key == Key);
        for (var i = 0; i < students * tests; i++)
        {
            if (i % tests == 0)
            {
                var id = Guid.NewGuid().ToString();
                db.Users.Add(new ApplicationUser { Id = id, UserName = $"{id}@example.com" });
            }

            db.TestSessions.Add(new TestSession
            {
                UserId = db.Users.Local.Last().Id,
                ChapterId = question.ChapterId,
                FinishedAt = new DateTime(2026, 12, 22),
                Answers =
                [
                    new Answer
                    {
                        QuestionId = question.Id,
                        SelectedIndex = i < wrong ? wrongIndex : CorrectIndex,
                        IsCorrect = i >= wrong,
                        ExpectedChance = chance,
                        Seconds = 12.5,
                        AnsweredAt = new DateTime(2026, 12, 22, 18, 30, 0)
                    }
                ]
            });
        }

        await db.SaveChangesAsync();
    }
}
