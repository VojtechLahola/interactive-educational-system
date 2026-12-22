using EduSystem.Core.Model;

namespace EduSystem.Core.Adaptive;

/// <summary>
/// Estimates the user's level and picks questions that fit it.
/// Based on the Elo rating system as described in: PELÁNEK, Radek. Applications of the Elo rating
/// system in adaptive educational systems. Computers &amp; Education, 2016.
/// The weighting by answer time is our own addition.
/// </summary>
public static class AdaptiveEngine
{
    public const double TargetChance = 0.75;

    public const double FirstStep = 1.0;

    /// <summary>How quickly the steps get smaller with more answers. The value comes from Pelánek.</summary>
    public const double StepDecrease = 0.05;

    public const double SlowestAnswerWeight = 0.5;
    public const double FastestAnswerWeight = 1.25;

    private const double RepeatPenalty = 0.15;

    public static double ExpectedChance(double level, Question question)
    {
        var guess = 1.0 / question.Options.Count;
        return guess + (1 - guess) / (1 + Math.Exp(question.Difficulty - level));
    }

    public static double UpdateLevel(
        double level, Question question, bool isCorrect, double seconds, int answersBefore)
    {
        var step = Step(answersBefore);
        var chance = ExpectedChance(level, question);
        if (!isCorrect)
        {
            return level - step * chance;
        }

        return level + step * (1 - chance) * TimeWeight(seconds, question.ExpectedSeconds);
    }

    public static double Step(int answersBefore) => FirstStep / (1 + StepDecrease * answersBefore);

    public static double TimeWeight(double seconds, double expectedSeconds) =>
        Math.Clamp(expectedSeconds / Math.Max(seconds, 1), SlowestAnswerWeight, FastestAnswerWeight);

    public static Question? SelectNext(
        double level,
        IEnumerable<Question> candidates,
        IReadOnlySet<int>? recentQuestionIds = null) =>
        candidates
            .OrderBy(q => Math.Abs(ExpectedChance(level, q) - TargetChance)
                + (recentQuestionIds?.Contains(q.Id) == true ? RepeatPenalty : 0))
            .ThenBy(q => q.Id)
            .FirstOrDefault();

    public static int ToPercent(double level) =>
        (int)Math.Round(100 / (1 + Math.Exp(-level)));
}
