namespace EduSystem.Core.Model;

public class ReviewItem
{
    public required string UserId { get; set; }
    public int QuestionId { get; set; }
    public Question? Question { get; set; }
    public int Box { get; set; } = 1;
    public DateTime DueAt { get; set; }
}
