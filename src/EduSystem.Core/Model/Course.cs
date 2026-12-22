namespace EduSystem.Core.Model;

public class Course
{
    public int Id { get; set; }
    public required string Slug { get; set; }
    public required string Name { get; set; }

    public required string ShortName { get; set; }
    public required string Description { get; set; }
    public bool IsAvailable { get; set; }
    public int Order { get; set; }

    public List<Chapter> Chapters { get; set; } = [];
}
