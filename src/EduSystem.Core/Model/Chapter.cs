namespace EduSystem.Core.Model;

public class Chapter
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public Course? Course { get; set; }

    public required string Slug { get; set; }
    public required string Title { get; set; }
    public required string Summary { get; set; }
    public int Order { get; set; }

    public List<Lesson> Lessons { get; set; } = [];
    public List<Question> Questions { get; set; } = [];
}
