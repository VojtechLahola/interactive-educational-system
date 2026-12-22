namespace EduSystem.Core.Model;

public class LessonNote
{
    public const int MaxLength = 2000;

    public required string UserId { get; set; }
    public int LessonId { get; set; }
    public Lesson? Lesson { get; set; }
    public required string Text { get; set; }
    public DateTime UpdatedAt { get; set; }
}
