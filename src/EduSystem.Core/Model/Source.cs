namespace EduSystem.Core.Model;

public enum SourceKind
{
    Content,
    Design,
    Method
}

public class Source
{
    public int Id { get; set; }
    public required string Key { get; set; }
    public SourceKind Kind { get; set; }
    public required string Name { get; set; }

    public required string UsedFor { get; set; }
    public required string Author { get; set; }
    public required string Title { get; set; }
    public required string Publication { get; set; }
    public int? Year { get; set; }
    public DateOnly AccessedOn { get; set; }
    public required string Url { get; set; }
    public string? License { get; set; }
}
