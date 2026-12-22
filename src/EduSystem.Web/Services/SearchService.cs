using EduSystem.Core.Model;
using EduSystem.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace EduSystem.Web.Services;

public record SearchGroup(string Title, List<SearchResult> Results);

public record SearchResult(string Title, string Url, string Excerpt, bool IsCode);

public class SearchService(IDbContextFactory<ApplicationDbContext> dbFactory)
{
    public const int MaxQueryLength = 100;
    private const int MaxResults = 20;
    private const int LongestLead = 30;
    private const int ShortLead = 12;

    public async Task<List<SearchGroup>> SearchAsync(string query)
    {
        var words = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0 || query.Length > MaxQueryLength)
        {
            return [];
        }

        // The best matches are picked first, so that one course cannot push out the titles of another.
        var matches = (await GetLessonsAsync())
            .Where(l => words.All(word => FindRank(l, word) is not null))
            .Select(l => (Lesson: l, Rank: words.Max(word => FindRank(l, word))))
            .OrderBy(m => m.Rank)
            .ThenBy(m => m.Lesson.Chapter!.Course!.Order)
            .ThenBy(m => m.Lesson.Chapter!.Order)
            .Take(MaxResults)
            .OrderBy(m => m.Lesson.Chapter!.Course!.Order)
            .ThenBy(m => m.Lesson.Chapter!.Order)
            .ThenBy(m => m.Rank)
            .ThenBy(m => m.Lesson.Order)
            .Select(m => m.Lesson)
            .ToList();

        var hasManyCourses = matches.Select(l => l.Chapter!.CourseId).Distinct().Count() > 1;
        return matches
            .GroupBy(l => l.ChapterId)
            .Select(g => new SearchGroup(
                g.First().Chapter!.GetTitle(hasManyCourses),
                g.Select(l => ToResult(l, words)).ToList()))
            .ToList();
    }

    private async Task<List<Lesson>> GetLessonsAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.Lessons
            .AsNoTracking()
            .Include(l => l.Chapter!.Course)
            .Where(l => l.Chapter!.Course!.IsAvailable)
            .ToListAsync();
    }

    // Title comes first, then the points, then the code.
    private static int? FindRank(Lesson lesson, string word)
    {
        if (Contains(lesson.Title, word))
        {
            return 0;
        }

        if (lesson.Points.Exists(p => Contains(p, word)))
        {
            return 1;
        }

        return lesson.CodeLines.Exists(c => Contains(c, word)) ? 2 : null;
    }

    private static SearchResult ToResult(Lesson lesson, string[] words)
    {
        var lines = lesson.Points.Select(p => (Text: p, IsCode: false))
            .Concat(lesson.CodeLines.Select(c => (Text: c.Trim(), IsCode: true)));
        var (excerpt, isCode) = lines.MaxBy(line => words.Count(word => Contains(line.Text, word)));

        var url = $"learn/{lesson.Chapter!.Course!.Slug}/{lesson.Chapter.Slug}/{lesson.Slug}";
        return new SearchResult(lesson.Title, url, Shorten(excerpt ?? "", words), isCode);
    }

    // On a phone only the start of the line is visible, so a late match moves closer to it.
    private static string Shorten(string line, string[] words)
    {
        var first = words
            .Select(word => line.IndexOf(word, StringComparison.OrdinalIgnoreCase))
            .Where(index => index >= 0)
            .DefaultIfEmpty(0)
            .Min();
        return first <= LongestLead ? line : "… " + line[(line.LastIndexOf(' ', first - ShortLead) + 1)..];
    }

    private static bool Contains(string text, string word) =>
        text.Contains(word, StringComparison.OrdinalIgnoreCase);
}
