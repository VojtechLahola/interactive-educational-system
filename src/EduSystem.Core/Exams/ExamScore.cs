using EduSystem.Core.Model;

namespace EduSystem.Core.Exams;

public record ChapterScore(string Title, int Correct, int Total);

public record ExamScore(int Correct, int Total, IReadOnlyList<ChapterScore> Chapters)
{
    public int Percent => Correct * 100 / Total;
    public bool IsPassed => ExamRules.IsPassed(Correct, Total);

    public static ExamScore Calculate(Exam exam) => new(
        exam.Answers.Count(IsCorrect),
        exam.Answers.Count,
        exam.Answers
            .GroupBy(a => a.Question!.ChapterId)
            .Select(g => (g.First().Question!.Chapter, Answers: g))
            .OrderBy(g => g.Chapter!.Order)
            .Select(g => new ChapterScore(g.Chapter!.Title, g.Answers.Count(IsCorrect), g.Answers.Count()))
            .ToList());

    public static bool IsCorrect(ExamAnswer answer) => answer.SelectedIndex == answer.Question!.CorrectIndex;
}
