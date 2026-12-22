using EduSystem.Core.Model;

namespace EduSystem.Simulation;

/// <summary>
/// A student with known real levels. The reaction to every question is decided in advance, so all
/// methods are compared on the same students giving the same answers.
/// </summary>
public class SimulatedStudent
{
    private readonly Dictionary<int, (bool IsCorrect, double Seconds)> reactions = [];

    public SimulatedStudent(
        Random random, Scenario scenario, IReadOnlyList<List<Question>> chapters)
    {
        var firstLevel = NextNormal(random);
        RealLevels = chapters.Select((_, i) => firstLevel + i * scenario.Learning).ToArray();
        foreach (var (question, level) in chapters.SelectMany((c, i) => c.Select(q => (q, RealLevels[i]))))
        {
            // Every student gets new errors, so the result does not depend on one lucky set of difficulties.
            var realDifficulty = question.Difficulty + scenario.DifficultyError * NextNormal(random);
            var advantage = level - realDifficulty;
            var knows = 1 / (1 + Math.Exp(-advantage));
            var chance = scenario.GuessChance + (1 - scenario.GuessChance) * knows;
            var isCorrect = random.NextDouble() < chance;
            var seconds = question.ExpectedSeconds
                * Math.Exp(Scenario.TimeSpread * NextNormal(random) - scenario.SpeedEffect * advantage);
            reactions[question.Id] = (isCorrect, seconds);
        }
    }

    /// <summary>The real level in each chapter.</summary>
    public double[] RealLevels { get; }

    public (bool IsCorrect, double Seconds) Answer(Question question) => reactions[question.Id];

    /// <summary>A random number from the normal distribution with mean 0 and deviation 1 (Box-Muller).</summary>
    public static double NextNormal(Random random) =>
        Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
}
