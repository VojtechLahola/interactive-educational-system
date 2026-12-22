using System.Text.Json;
using System.Text.Json.Serialization;
using EduSystem.Core.Model;
using EduSystem.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace EduSystem.Web.Services;

/// <summary>
/// Copies courses, lessons, questions and sources from the JSON files in the Content folder to the
/// database. Existing rows are updated in place, so the content can change without losing results.
/// </summary>
public class ContentSeeder(ApplicationDbContext db)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public async Task SeedAsync(string contentFolder)
    {
        var sources = await ReadAsync<List<Source>>(Path.Combine(contentFolder, "sources.json"));
        var courses = await ReadAsync<List<CourseContent>>(Path.Combine(contentFolder, "courses.json"));

        await SeedSourcesAsync(sources);
        for (var i = 0; i < courses.Count; i++)
        {
            await SeedCourseAsync(courses[i], order: i + 1);
        }

        await db.SaveChangesAsync();
    }

    private async Task SeedSourcesAsync(List<Source> sources)
    {
        var existing = await db.Sources.ToDictionaryAsync(s => s.Key);
        foreach (var source in sources)
        {
            if (existing.TryGetValue(source.Key, out var saved))
            {
                source.Id = saved.Id;
                db.Entry(saved).CurrentValues.SetValues(source);
            }
            else
            {
                db.Sources.Add(source);
            }
        }

        await db.SaveChangesAsync();
    }

    private async Task SeedCourseAsync(CourseContent content, int order)
    {
        var sources = await db.Sources.ToDictionaryAsync(s => s.Key);
        var course = await db.Courses
            .Include(c => c.Chapters).ThenInclude(c => c.Lessons)
            .Include(c => c.Chapters).ThenInclude(c => c.Questions)
            .AsSplitQuery()
            .SingleOrDefaultAsync(c => c.Slug == content.Slug);

        if (course is null)
        {
            course = new Course { Slug = content.Slug, Name = "", ShortName = "", Description = "" };
            db.Courses.Add(course);
        }

        course.Name = content.Name;
        course.ShortName = content.ShortName;
        course.Description = content.Description;
        course.IsAvailable = content.IsAvailable;
        course.Order = order;

        for (var i = 0; i < content.Chapters.Count; i++)
        {
            SeedChapter(course, content.Chapters[i], order: i + 1, sources);
        }
    }

    private static void SeedChapter(
        Course course, ChapterContent content, int order, Dictionary<string, Source> sources)
    {
        var chapter = course.Chapters.SingleOrDefault(c => c.Slug == content.Slug);
        if (chapter is null)
        {
            chapter = new Chapter { Slug = content.Slug, Title = "", Summary = "" };
            course.Chapters.Add(chapter);
        }

        chapter.Title = content.Title;
        chapter.Summary = content.Summary;
        chapter.Order = order;

        for (var i = 0; i < content.Lessons.Count; i++)
        {
            var item = content.Lessons[i];
            var lesson = chapter.Lessons.SingleOrDefault(l => l.Slug == item.Slug);
            if (lesson is null)
            {
                lesson = new Lesson { Slug = item.Slug, Title = "", Quote = "" };
                chapter.Lessons.Add(lesson);
            }

            lesson.Title = item.Title;
            lesson.Source = sources[item.Source];
            lesson.Quote = item.Quote;
            lesson.Points = item.Points;
            lesson.CodeLines = item.CodeLines;
            lesson.IsCodeFromSource = item.IsCodeFromSource;
            lesson.Steps = item.Steps;
            lesson.Order = i + 1;
        }

        foreach (var item in content.Questions)
        {
            var question = chapter.Questions.SingleOrDefault(q => q.Key == item.Key);
            if (question is null)
            {
                question = new Question { Key = item.Key, Text = "", Explanation = "" };
                chapter.Questions.Add(question);
            }

            question.Lesson = chapter.Lessons.Single(l => l.Slug == item.Lesson);
            question.Text = item.Text;
            question.Code = item.Code;
            question.Options = item.Options;
            question.CorrectIndex = item.CorrectIndex;
            question.Explanation = item.Explanation;
            question.Difficulty = item.Difficulty;
            question.ExpectedSeconds = item.ExpectedSeconds;
        }
    }

    private static async Task<T> ReadAsync<T>(string path)
    {
        await using var stream = File.OpenRead(path);
        return await JsonSerializer.DeserializeAsync<T>(stream, JsonOptions)
            ?? throw new InvalidOperationException($"The content file '{path}' is empty.");
    }

    private record CourseContent(
        string Slug, string Name, string ShortName, string Description, bool IsAvailable,
        List<ChapterContent> Chapters);

    private record ChapterContent(string Slug, string Title, string Summary)
    {
        public List<LessonContent> Lessons { get; init; } = [];
        public List<QuestionContent> Questions { get; init; } = [];
    }

    private record LessonContent(
        string Slug, string Title, string Source, string Quote, List<string> Points,
        bool IsCodeFromSource, List<string> CodeLines, List<CodeStep> Steps);

    private record QuestionContent(
        string Key, string Lesson, string Text, string? Code, List<string> Options, int CorrectIndex,
        string Explanation, double Difficulty, int ExpectedSeconds);
}
