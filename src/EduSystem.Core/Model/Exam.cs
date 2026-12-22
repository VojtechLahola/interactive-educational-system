namespace EduSystem.Core.Model;

public class Exam
{
    public int Id { get; set; }
    public required string UserId { get; set; }
    public int CourseId { get; set; }
    public Course? Course { get; set; }

    public DateTime StartedAt { get; set; }
    public DateTime? FinishedAt { get; set; }

    public List<ExamAnswer> Answers { get; set; } = [];
}
