namespace EduSystem.Core.Model;

public class TestSession
{
    public int Id { get; set; }
    public required string UserId { get; set; }
    public int ChapterId { get; set; }
    public Chapter? Chapter { get; set; }

    public DateTime StartedAt { get; set; }

    public DateTime? FinishedAt { get; set; }
    public double LevelBefore { get; set; }
    public double LevelAfter { get; set; }

    public List<Answer> Answers { get; set; } = [];
}
