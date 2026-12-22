using EduSystem.Core.Adaptive;
using EduSystem.Core.Model;

namespace EduSystem.Simulation;

/// <summary>Average results of one method after a number of tests.</summary>
/// <param name="Error">Typical distance between the estimated and the real level (root mean square error).</param>
/// <param name="Margin">The error is within this distance with 95% confidence.</param>
/// <param name="Bias">Average of estimated minus real level. Above 0 means that levels are too high.</param>
public record Result(int Tests, double Error, double Margin, double Bias, double Correlation, double ShareCorrect);

/// <summary>Sends students through one test in every chapter, with the same rules as the app.</summary>
public class Simulator(IReadOnlyList<List<Question>> chapters, int questionsPerTest)
{
    /// <summary>Level estimates of all students after each test, together with the shares of correct answers.</summary>
    public record Run(double[][] Levels, double[] ShareCorrect);

    public List<SimulatedStudent> CreateStudents(Scenario scenario, int count, int seed)
    {
        var random = new Random(seed);
        return Enumerable.Range(0, count).Select(_ => new SimulatedStudent(random, scenario, chapters)).ToList();
    }

    public Run RunTests(Method method, IReadOnlyList<SimulatedStudent> students, int seed)
    {
        var random = new Random(seed);
        var levels = chapters.Select(_ => new double[students.Count]).ToArray();
        var correct = new double[chapters.Count];
        for (var s = 0; s < students.Count; s++)
        {
            var level = 0.0;
            for (var c = 0; c < chapters.Count; c++)
            {
                var remaining = chapters[c].ToList();
                for (var i = 0; i < questionsPerTest; i++)
                {
                    var question = method.IsAdaptive
                        ? AdaptiveEngine.SelectNext(level, remaining)!
                        : remaining[random.Next(remaining.Count)];
                    remaining.Remove(question);

                    var (isCorrect, seconds) = students[s].Answer(question);
                    // The expected time has a weight of exactly 1, so it switches the time weighting off.
                    level = AdaptiveEngine.UpdateLevel(
                        level, question, isCorrect, method.UsesTime ? seconds : question.ExpectedSeconds,
                        answersBefore: c * questionsPerTest + i);
                    correct[c] += isCorrect ? 1 : 0;
                }

                levels[c][s] = level;
            }
        }

        return new Run(levels, correct.Select(n => n / students.Count / questionsPerTest).ToArray());
    }

    public static List<Result> Summarize(Run run, IReadOnlyList<SimulatedStudent> students)
    {
        return run.Levels.Select((levels, i) =>
        {
            var real = students.Select(s => s.RealLevels[i]).ToArray();
            var differences = levels.Zip(real, (estimated, actual) => estimated - actual).ToArray();
            var squares = differences.Select(d => d * d).ToArray();
            var mean = squares.Average();
            var error = Math.Sqrt(mean);
            var spread = Math.Sqrt(squares.Average(x => (x - mean) * (x - mean)));
            return new Result(
                i + 1,
                error,
                1.96 * spread / (2 * error * Math.Sqrt(squares.Length)),
                differences.Average(),
                Correlation(levels, real),
                run.ShareCorrect[i]);
        }).ToList();
    }

    private static double Correlation(double[] a, double[] b)
    {
        double meanA = a.Average(), meanB = b.Average();
        var together = a.Zip(b, (x, y) => (x - meanA) * (y - meanB)).Sum();
        return together / Math.Sqrt(a.Sum(x => (x - meanA) * (x - meanA)) * b.Sum(y => (y - meanB) * (y - meanB)));
    }
}
