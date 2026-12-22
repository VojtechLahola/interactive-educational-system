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

    public double ExpectedChance { get; set; }
    public double LevelAfter { get; set; }
    public DateTime AnsweredAt { get; set; }
}
