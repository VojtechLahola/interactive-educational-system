namespace EduSystem.Core.Exams;

public static class ExamRules
{
    public const int QuestionCount = 20;
    public const int Minutes = 30;
    public const int PassingPercent = 70;

    public static DateTime Deadline(DateTime startedAt) => startedAt.AddMinutes(Minutes);

    public static bool IsPassed(int correct, int total) => total > 0 && correct * 100 >= total * PassingPercent;

    public static DateOnly NextAttempt(DateTime finishedAt) => DateOnly.FromDateTime(finishedAt).AddDays(1);
}
