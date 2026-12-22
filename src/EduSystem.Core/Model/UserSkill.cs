namespace EduSystem.Core.Model;

public class UserSkill
{
    public required string UserId { get; set; }
    public int CourseId { get; set; }
    public Course? Course { get; set; }
    public double Level { get; set; }
}
