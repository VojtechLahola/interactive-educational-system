namespace EduSystem.Core.Model;

public class Question
{
    public int Id { get; set; }

    public required string Key { get; set; }
    public int ChapterId { get; set; }
    public Chapter? Chapter { get; set; }

    public int LessonId { get; set; }
    public Lesson? Lesson { get; set; }

    public required string Text { get; set; }
    public string? Code { get; set; }
    public List<string> Options { get; set; } = [];
    public int CorrectIndex { get; set; }
    public required string Explanation { get; set; }

    /// <summary>Difficulty on the same scale as the user's level, 0 is average.</summary>
    public double Difficulty { get; set; }

    public int ExpectedSeconds { get; set; }
}
