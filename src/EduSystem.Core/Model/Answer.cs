namespace EduSystem.Core.Model;

public class Answer
{
    public int Id { get; set; }
    public int TestSessionId { get; set; }
    public TestSession? TestSession { get; set; }
    public int QuestionId { get; set; }
    public Question? Question { get; set; }

    public int SelectedIndex { get; set; }
    public bool IsCorrect { get; set; }
    public double Seconds { get; set; }

    /// <summary>
    /// Chance of a correct answer the app expected before the user answered.
    /// Stored so the accuracy of the adaptive algorithm can be evaluated later.
    /// </summary>
    public double ExpectedChance { get; set; }
    public double LevelAfter { get; set; }
    public DateTime AnsweredAt { get; set; }
}
