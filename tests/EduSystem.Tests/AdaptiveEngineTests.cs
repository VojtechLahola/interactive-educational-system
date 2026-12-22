using EduSystem.Core.Adaptive;
using EduSystem.Core.Model;

namespace EduSystem.Tests;

public class AdaptiveEngineTests
{
    private static Question CreateQuestion(int id, double difficulty, int expectedSeconds = 20) => new()
    {
        Id = id,
        Key = $"q{id}",
        Text = "",
        Explanation = "",
        Options = ["A", "B", "C", "D"],
        Difficulty = difficulty,
        ExpectedSeconds = expectedSeconds
    };

    [Fact]
    public void Chance_is_between_guessing_and_certainty()
    {
        var question = CreateQuestion(1, 1.2);

        Assert.Equal(0.25, AdaptiveEngine.ExpectedChance(-20, question), 5);
        Assert.Equal(0.625, AdaptiveEngine.ExpectedChance(1.2, question), 5);
        Assert.Equal(1, AdaptiveEngine.ExpectedChance(20, question), 5);
    }

    [Fact]
    public void Correct_answer_raises_level_and_wrong_answer_lowers_it()
    {
        var question = CreateQuestion(1, 0);

        Assert.True(AdaptiveEngine.UpdateLevel(0, question, true, 20, 0) > 0);
        Assert.True(AdaptiveEngine.UpdateLevel(0, question, false, 20, 0) < 0);
    }

    [Fact]
    public void Quick_correct_answer_raises_level_more_than_slow_one()
    {
        var question = CreateQuestion(1, 0);

        var quick = AdaptiveEngine.UpdateLevel(0, question, true, 5, 0);
        var slow = AdaptiveEngine.UpdateLevel(0, question, true, 120, 0);

        Assert.True(quick > slow);
        Assert.True(slow > 0);
    }

    [Fact]
    public void Time_does_not_matter_for_wrong_answers()
    {
        var question = CreateQuestion(1, 0);

        Assert.Equal(
            AdaptiveEngine.UpdateLevel(0, question, false, 2, 0),
            AdaptiveEngine.UpdateLevel(0, question, false, 200, 0));
    }

    [Fact]
    public void Later_answers_move_the_level_less()
    {
        var question = CreateQuestion(1, 0);

        var first = AdaptiveEngine.UpdateLevel(0, question, true, 20, answersBefore: 0);
        var later = AdaptiveEngine.UpdateLevel(0, question, true, 20, answersBefore: 20);

        Assert.Equal(first / 2, later, 5);
    }

    [Fact]
    public void Picks_question_closest_to_target_chance()
    {
        // At level 0 a 75% chance means a difficulty of about -0.7, because users can also guess.
        var questions = new[] { CreateQuestion(1, -3), CreateQuestion(2, -0.7), CreateQuestion(3, 2) };

        Assert.Equal(2, AdaptiveEngine.SelectNext(0, questions)?.Id);
    }

    [Fact]
    public void Prefers_similar_question_that_was_not_in_the_previous_test()
    {
        var questions = new[] { CreateQuestion(1, -0.7), CreateQuestion(2, -0.5) };

        Assert.Equal(2, AdaptiveEngine.SelectNext(0, questions, new HashSet<int> { 1 })?.Id);
    }

    [Fact]
    public void Returns_nothing_when_there_are_no_questions() =>
        Assert.Null(AdaptiveEngine.SelectNext(0, []));

    [Theory]
    [InlineData(0, 50)]
    [InlineData(-10, 0)]
    [InlineData(10, 100)]
    public void Converts_level_to_percent(double level, int percent) =>
        Assert.Equal(percent, AdaptiveEngine.ToPercent(level));

    [Fact]
    public void Simulated_stronger_students_reach_a_higher_level()
    {
        var weak = AverageLevelOfSimulatedStudents(-1.5);
        var average = AverageLevelOfSimulatedStudents(0);
        var strong = AverageLevelOfSimulatedStudents(1.5);

        Assert.True(weak < average && average < strong, $"{weak:F2} {average:F2} {strong:F2}");
    }

    private static double AverageLevelOfSimulatedStudents(double realLevel)
    {
        var random = new Random(2026);
        var questions = Enumerable.Range(1, 40).Select(i => CreateQuestion(i, -3 + i * 0.15)).ToList();

        return Enumerable.Range(0, 200).Average(_ =>
        {
            var level = 0.0;
            var remaining = questions.ToList();
            for (var i = 0; i < 12; i++)
            {
                var question = AdaptiveEngine.SelectNext(level, remaining)!;
                remaining.Remove(question);
                var isCorrect = random.NextDouble() < AdaptiveEngine.ExpectedChance(realLevel, question);
                level = AdaptiveEngine.UpdateLevel(level, question, isCorrect, question.ExpectedSeconds, i);
            }
            return level;
        });
    }
}
