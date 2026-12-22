using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using EduSystem.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace EduSystem.Web.Services;

public class AnswerExport(IDbContextFactory<ApplicationDbContext> dbFactory)
{
    private const string Header = "student,question,course,chapter,difficulty,expected_chance,correct,seconds,date";

    public async Task<string> CreateCsvAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var answers = await db.Answers
            .Select(a => new
            {
                a.TestSession!.UserId,
                a.Question!.Key,
                Course = a.Question.Chapter!.Course!.Slug,
                Chapter = a.Question.Chapter.Slug,
                a.Question.Difficulty,
                a.ExpectedChance,
                a.IsCorrect,
                a.Seconds,
                Date = a.AnsweredAt
            })
            .ToListAsync();
        var numbers = PickNumbers(answers.Select(a => a.UserId).Distinct().ToList());

        var csv = new StringBuilder(Header).Append("\r\n");
        // The order must not follow the database, or it would show who signed up or answered first.
        foreach (var a in answers.OrderBy(a => numbers[a.UserId]).ThenBy(a => a.Date.Date).ThenBy(a => a.Key))
        {
            csv.Append(CultureInfo.InvariantCulture, $"{numbers[a.UserId]},{Text(a.Key)},{Text(a.Course)},{Text(a.Chapter)},")
                .Append(CultureInfo.InvariantCulture, $"{a.Difficulty:0.###},{a.ExpectedChance:0.###},{(a.IsCorrect ? 1 : 0)},")
                .Append(CultureInfo.InvariantCulture, $"{a.Seconds:0.#},{a.Date:yyyy-MM-dd}\r\n");
        }

        return csv.ToString();
    }

    private static Dictionary<string, int> PickNumbers(List<string> userIds)
    {
        var numbers = new HashSet<int>();
        while (numbers.Count < userIds.Count)
        {
            numbers.Add(RandomNumberGenerator.GetInt32(100_000, 1_000_000_000));
        }

        return userIds.Zip(numbers).ToDictionary(x => x.First, x => x.Second);
    }

    public static string Text(string value)
    {
        // A spreadsheet would run a cell that starts with one of these as a formula.
        if (value.TrimStart(' ') is ['=' or '+' or '-' or '@' or '\t' or '\r' or '\n', ..])
        {
            value = "'" + value;
        }

        return value.AsSpan().IndexOfAny(",\"\r\n") >= 0 ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
    }
}
