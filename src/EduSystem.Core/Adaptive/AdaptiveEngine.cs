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
    /// <summary>The app looks for questions the user answers correctly about this often.</summary>
    public const double TargetChance = 0.75;

    /// <summary>How strongly the first answer moves the level.</summary>
    public const double FirstStep = 1.0;

    /// <summary>How quickly the steps get smaller with more answers. The value comes from Pelánek.</summary>
    public const double StepDecrease = 0.05;

    public const double SlowestAnswerWeight = 0.5;
    public const double FastestAnswerWeight = 1.25;

    /// <summary>Makes a question from the previous test less attractive than a similar new one.</summary>
    private const double RepeatPenalty = 0.15;

    /// <summary>
    /// Expected chance of a correct answer, from 0 to 1. Even a user who knows nothing can guess
    /// one of the options, so the chance never falls below 1 / number of options.
    /// </summary>
    public static double ExpectedChance(double level, Question question)
    {
        var guess = 1.0 / question.Options.Count;
        return guess + (1 - guess) / (1 + Math.Exp(question.Difficulty - level));
    }

    /// <summary>
    /// Returns the new level after an answer. A quick correct answer raises the level more than
    /// a slow one. The time of a wrong answer does not matter.
    /// </summary>
    /// <param name="answersBefore">How many questions of the course the user answered before this one.</param>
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

    /// <summary>
    /// The first answers move the level a lot, because the app knows nothing about the user yet.
    /// Later answers only make it more precise.
    /// </summary>
    public static double Step(int answersBefore) => FirstStep / (1 + StepDecrease * answersBefore);

    public static double TimeWeight(double seconds, double expectedSeconds) =>
        Math.Clamp(expectedSeconds / Math.Max(seconds, 1), SlowestAnswerWeight, FastestAnswerWeight);

    /// <summary>
    /// Picks the question whose expected chance is closest to <see cref="TargetChance"/>,
    /// or null when there are no candidates.
    /// </summary>
    public static Question? SelectNext(
        double level,
        IEnumerable<Question> candidates,
        IReadOnlySet<int>? recentQuestionIds = null) =>
        candidates
            .OrderBy(q => Math.Abs(ExpectedChance(level, q) - TargetChance)
                + (recentQuestionIds?.Contains(q.Id) == true ? RepeatPenalty : 0))
            .ThenBy(q => q.Id)
            .FirstOrDefault();

    /// <summary>Converts the internal level to the 0 to 100 scale shown to the user.</summary>
    public static int ToPercent(double level) =>
        (int)Math.Round(100 / (1 + Math.Exp(-level)));
}
