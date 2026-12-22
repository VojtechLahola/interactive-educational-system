namespace EduSystem.Core.Model;

public enum SourceKind
{
    Content,
    Design,
    Method
}

/// <summary>A cited source of lesson content, design inspiration or a method used in the app.</summary>
public class Source
{
    public int Id { get; set; }
    public required string Key { get; set; }
    public SourceKind Kind { get; set; }
    public required string Name { get; set; }

    /// <summary>What the app took from the source.</summary>
    public required string UsedFor { get; set; }
    public required string Author { get; set; }
    public required string Title { get; set; }
    public required string Publication { get; set; }
    public int? Year { get; set; }
    public DateOnly AccessedOn { get; set; }
    public required string Url { get; set; }
    public string? License { get; set; }
}
