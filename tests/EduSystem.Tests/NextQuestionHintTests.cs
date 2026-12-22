using EduSystem.Core.Model;
using EduSystem.Web.Services;

namespace EduSystem.Tests;

public class NextQuestionHintTests
{
    [Theory]
    [InlineData(true, 1.0, "The next question is a bit harder.")]
    [InlineData(false, -1.0, "The next question is a bit easier.")]
    [InlineData(false, 1.0, "")]
    [InlineData(true, -1.0, "")]
    [InlineData(true, 0.0, "")]
    [InlineData(true, null, "")]
    public void Agrees_with_the_answer(bool isCorrect, double? nextDifficulty, string expected)
    {
        var next = nextDifficulty is { } difficulty ? CreateQuestion(difficulty) : null;

        Assert.Equal(expected, NextQuestionHint.Describe(CreateQuestion(0), isCorrect, next));
    }

    private static Question CreateQuestion(double difficulty) =>
        new() { Key = "key", Text = "", Explanation = "", Difficulty = difficulty };
}
