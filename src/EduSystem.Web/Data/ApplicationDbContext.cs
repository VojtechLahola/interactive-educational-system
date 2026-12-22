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
    public DbSet<LessonRead> LessonReads => Set<LessonRead>();
    public DbSet<LessonNote> LessonNotes => Set<LessonNote>();
    public DbSet<ReviewItem> ReviewItems => Set<ReviewItem>();
    public DbSet<ReviewAnswer> ReviewAnswers => Set<ReviewAnswer>();
    public DbSet<Exam> Exams => Set<Exam>();
    public DbSet<ExamAnswer> ExamAnswers => Set<ExamAnswer>();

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

        builder.Entity<LessonRead>(read =>
        {
            read.HasKey(r => new { r.UserId, r.LessonId });
            read.HasOne<ApplicationUser>().WithMany().HasForeignKey(r => r.UserId);
        });

        builder.Entity<LessonNote>(note =>
        {
            note.HasKey(n => new { n.UserId, n.LessonId });
            note.HasOne<ApplicationUser>().WithMany().HasForeignKey(n => n.UserId);
            note.Property(n => n.Text).HasMaxLength(LessonNote.MaxLength);
        });

        builder.Entity<ReviewItem>(item =>
        {
            item.HasKey(i => new { i.UserId, i.QuestionId });
            item.HasOne<ApplicationUser>().WithMany().HasForeignKey(i => i.UserId);
        });

        builder.Entity<ReviewAnswer>(answer =>
        {
            answer.HasIndex(a => new { a.UserId, a.AnsweredAt });
            answer.HasOne<ApplicationUser>().WithMany().HasForeignKey(a => a.UserId);
        });

        builder.Entity<Exam>().HasOne<ApplicationUser>().WithMany().HasForeignKey(e => e.UserId);
        builder.Entity<ExamAnswer>().HasKey(a => new { a.ExamId, a.QuestionId });
    }
}
