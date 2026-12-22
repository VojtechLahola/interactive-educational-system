using EduSystem.Core.Model;

namespace EduSystem.Web.Services;

public static class NextQuestionHint
{
    // The best remaining question can be harder even after a mistake, and saying so would only confuse.
    public static string Describe(Question answered, bool isCorrect, Question? next) =>
        (isCorrect, next?.Difficulty.CompareTo(answered.Difficulty)) switch
        {
            (true, > 0) => "The next question is a bit harder.",
            (false, < 0) => "The next question is a bit easier.",
            _ => ""
        };
}
