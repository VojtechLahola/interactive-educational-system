using EduSystem.Core.Model;
using EduSystem.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace EduSystem.Web.Services;

public record TeacherReport(
    int Students, int FinishedTests, AnswerAverages? Averages, List<ChanceGroup> Groups, List<QuestionReport> Questions);

public record AnswerAverages(double Correct, double Expected, double Seconds);

public record ChanceGroup(int From, int Answers, double Expected, double Correct)
{
    public int To => From + TeacherService.GroupSize;
}

public record QuestionReport(Question Question, int Answers, QuestionResult? Result);

public record QuestionResult(AnswerAverages Averages, List<int> Chosen, int? TopWrongOption, Verdict Verdict);

public enum Verdict
{
    AsExpected,
    Harder,
    Easier
}

public enum QuestionOrder
{
    Chapter,
    Question,
    Answers,
    Correct,
    Expected,
    Time
}

public class TeacherService(IDbContextFactory<ApplicationDbContext> dbFactory)
{
    public const int GroupSize = 10;
    public const int MinimumStudents = 3;
    public const int MinimumGroupAnswers = 5;
    public const int MinimumVerdictAnswers = 10;
    public const double VerdictDifference = 0.15;

    public async Task<TeacherReport> GetReportAsync(string courseSlug)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var questions = await db.Questions
            .AsNoTracking()
            .Include(q => q.Chapter)
            .Where(q => q.Chapter!.Course!.Slug == courseSlug)
            .OrderBy(q => q.Chapter!.Order).ThenBy(q => q.Id)
            .ToListAsync();
        var answers = await LoadAnswersAsync(db.Answers.Where(a => a.Question!.Chapter!.Course!.Slug == courseSlug));
        var finishedTests = await db.TestSessions
            .CountAsync(s => s.FinishedAt != null && s.Chapter!.Course!.Slug == courseSlug);

        var byQuestion = answers.ToLookup(a => a.QuestionId);
        return new TeacherReport(
            CountStudents(answers),
            finishedTests,
            HasEnoughStudents(answers) ? Average(answers) : null,
            GroupByChance(answers),
            questions.ConvertAll(q => Summarize(q, byQuestion[q.Id].ToList())));
    }

    public async Task<QuestionReport?> GetQuestionAsync(string key)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var question = await db.Questions
            .AsNoTracking()
            .Include(q => q.Chapter!.Course)
            .SingleOrDefaultAsync(q => q.Key == key);
        return question is null
            ? null
            : Summarize(question, await LoadAnswersAsync(db.Answers.Where(a => a.QuestionId == question.Id)));
    }

    public static List<QuestionReport> Sort(IEnumerable<QuestionReport> questions, QuestionOrder order, bool descending)
    {
        // Questions with hidden results stay at the end in both directions.
        var visibleFirst = questions.OrderBy(q => NeedsResult(order) && q.Result is null);
        return order switch
        {
            QuestionOrder.Question => Then(q => q.Question.Text),
            QuestionOrder.Answers => Then(q => q.Answers),
            QuestionOrder.Correct => Then(q => q.Result?.Averages.Correct),
            QuestionOrder.Expected => Then(q => q.Result?.Averages.Expected),
            QuestionOrder.Time => Then(q => q.Result?.Averages.Seconds),
            _ => Then(q => q.Question.Chapter!.Order)
        };

        List<QuestionReport> Then<T>(Func<QuestionReport, T> key) =>
            (descending ? visibleFirst.ThenByDescending(key) : visibleFirst.ThenBy(key)).ToList();
    }

    private static bool NeedsResult(QuestionOrder order) =>
        order is QuestionOrder.Correct or QuestionOrder.Expected or QuestionOrder.Time;

    private static Task<List<TestAnswer>> LoadAnswersAsync(IQueryable<Answer> answers) =>
        answers
            .Select(a => new TestAnswer(
                a.QuestionId, a.TestSession!.UserId, a.SelectedIndex, a.IsCorrect, a.Seconds, a.ExpectedChance))
            .ToListAsync();

    private static List<ChanceGroup> GroupByChance(List<TestAnswer> answers) =>
        answers
            .GroupBy(a => Math.Min((int)(a.ExpectedChance * 100 / GroupSize), 100 / GroupSize - 1))
            .Where(g => g.Count() >= MinimumGroupAnswers && HasEnoughStudents(g))
            .OrderBy(g => g.Key)
            .Select(g => new ChanceGroup(
                g.Key * GroupSize, g.Count(), g.Average(a => a.ExpectedChance), ShareCorrect(g)))
            .ToList();

    private static QuestionReport Summarize(Question question, List<TestAnswer> answers)
    {
        if (!HasEnoughStudents(answers))
        {
            return new QuestionReport(question, answers.Count, Result: null);
        }

        var averages = Average(answers);
        var chosen = question.Options.Select((_, i) => answers.Count(a => a.SelectedIndex == i)).ToList();
        return new QuestionReport(question, answers.Count, new QuestionResult(
            averages, chosen, FindTopWrongOption(question, chosen), Judge(averages, answers.Count)));
    }

    private static int? FindTopWrongOption(Question question, List<int> chosen)
    {
        var wrong = Enumerable.Range(0, chosen.Count)
            .Where(i => i != question.CorrectIndex && chosen[i] > 0)
            .ToList();
        return wrong.Count > 0 ? wrong.MaxBy(i => chosen[i]) : null;
    }

    private static Verdict Judge(AnswerAverages averages, int answers)
    {
        var difference = Math.Round(averages.Correct - averages.Expected, 6);
        return difference switch
        {
            _ when answers < MinimumVerdictAnswers => Verdict.AsExpected,
            <= -VerdictDifference => Verdict.Harder,
            >= VerdictDifference => Verdict.Easier,
            _ => Verdict.AsExpected
        };
    }

    private static AnswerAverages Average(List<TestAnswer> answers) =>
        new(ShareCorrect(answers), answers.Average(a => a.ExpectedChance), answers.Average(a => a.Seconds));

    private static double ShareCorrect(IEnumerable<TestAnswer> answers) => answers.Average(a => a.IsCorrect ? 1.0 : 0);

    private static bool HasEnoughStudents(IEnumerable<TestAnswer> answers) => CountStudents(answers) >= MinimumStudents;

    private static int CountStudents(IEnumerable<TestAnswer> answers) => answers.Select(a => a.UserId).Distinct().Count();

    private record TestAnswer(
        int QuestionId, string UserId, int SelectedIndex, bool IsCorrect, double Seconds, double ExpectedChance);
}
