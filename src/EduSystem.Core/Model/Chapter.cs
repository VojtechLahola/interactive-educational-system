namespace EduSystem.Core.Model;

/// <summary>A group of lessons that ends with one test.</summary>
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
