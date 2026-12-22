namespace EduSystem.Core.Model;

/// <summary>One attempt at a chapter test.</summary>
public class TestSession
{
    public int Id { get; set; }
    public required string UserId { get; set; }
    public int ChapterId { get; set; }
    public Chapter? Chapter { get; set; }

    public DateTime StartedAt { get; set; }

    /// <summary>Null until the last question is answered.</summary>
    public DateTime? FinishedAt { get; set; }
    public double LevelBefore { get; set; }
    public double LevelAfter { get; set; }

    public List<Answer> Answers { get; set; } = [];
}
