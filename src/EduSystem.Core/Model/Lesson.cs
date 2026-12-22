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

    /// <summary>True when the example comes from the source, false when it was written for this app.</summary>
    public bool IsCodeFromSource { get; set; }
    public List<CodeStep> Steps { get; set; } = [];
    public int Order { get; set; }
}

/// <summary>One step of walking through a code example.</summary>
public class CodeStep
{
    /// <summary>Line that runs in this step, counted from 1.</summary>
    public int Line { get; set; }
    public string Variables { get; set; } = "";
    public string Output { get; set; } = "";
    public string Note { get; set; } = "";
}
