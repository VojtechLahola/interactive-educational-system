namespace EduSystem.Core.Model;

/// <summary>The user's current level in one course.</summary>
public class UserSkill
{
    public required string UserId { get; set; }
    public int CourseId { get; set; }
    public Course? Course { get; set; }
    public double Level { get; set; }
}
