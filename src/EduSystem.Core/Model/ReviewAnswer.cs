namespace EduSystem.Core.Model;

public class ReviewAnswer
{
    public int Id { get; set; }
    public required string UserId { get; set; }
    public int QuestionId { get; set; }
    public Question? Question { get; set; }
    public bool IsCorrect { get; set; }
    public DateTime AnsweredAt { get; set; }
}
