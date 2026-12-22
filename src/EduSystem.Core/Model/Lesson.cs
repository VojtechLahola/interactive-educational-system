namespace EduSystem.Core.Model;

public class Lesson
{
    public int Id { get; set; }
    public int ChapterId { get; set; }
    public Chapter? Chapter { get; set; }
    public int SourceId { get; set; }
    public Source? Source { get; set; }

    public required string Slug { get; set; }
    public required string Title { get; set; }

    /// <summary>Definition quoted word for word from <see cref="Source"/>.</summary>
    public required string Quote { get; set; }
    public List<string> Points { get; set; } = [];

    public List<string> CodeLines { get; set; } = [];

    public bool IsCodeFromSource { get; set; }
    public List<CodeStep> Steps { get; set; } = [];
    public int Order { get; set; }
}

public class CodeStep
{
    public int Line { get; set; }
    public string Variables { get; set; } = "";
    public string Output { get; set; } = "";
    public string Note { get; set; } = "";
}
