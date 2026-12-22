using EduSystem.Core.Model;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace EduSystem.Web.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<Chapter> Chapters => Set<Chapter>();
    public DbSet<Lesson> Lessons => Set<Lesson>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<Source> Sources => Set<Source>();
    public DbSet<TestSession> TestSessions => Set<TestSession>();
    public DbSet<Answer> Answers => Set<Answer>();
    public DbSet<UserSkill> UserSkills => Set<UserSkill>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Course>().HasIndex(c => c.Slug).IsUnique();
        builder.Entity<Chapter>().HasIndex(c => new { c.CourseId, c.Slug }).IsUnique();
        builder.Entity<Source>().HasIndex(s => s.Key).IsUnique();
        builder.Entity<Question>().HasIndex(q => q.Key).IsUnique();

        builder.Entity<Lesson>(lesson =>
        {
            lesson.HasIndex(l => new { l.ChapterId, l.Slug }).IsUnique();
            lesson.OwnsMany(l => l.Steps, steps => steps.ToJson());
        });

        builder.Entity<TestSession>()
            .HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(s => s.UserId);

        // A question can be answered only once in one test.
        builder.Entity<Answer>().HasIndex(a => new { a.TestSessionId, a.QuestionId }).IsUnique();

        builder.Entity<UserSkill>(skill =>
        {
            skill.HasKey(s => new { s.UserId, s.CourseId });
            skill.HasOne<ApplicationUser>().WithMany().HasForeignKey(s => s.UserId);
        });
    }
}
