namespace EduSystem.Core.Model;

public class LessonRead
{
    public required string UserId { get; set; }
    public int LessonId { get; set; }
    public Lesson? Lesson { get; set; }
    public DateTime ReadAt { get; set; }
}
