using System.Globalization;
using System.Text.Json;
using EduSystem.Core.Model;
using EduSystem.Simulation;

// Compares the adaptive test with a test of random questions on simulated students.
// Usage: dotnet run --project tools/EduSystem.Simulation [file.csv]
const int StudentCount = 10_000;
const int QuestionsPerTest = 6;
const int Seed = 2026;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var simulator = new Simulator(LoadChapters(), QuestionsPerTest);
var csv = new List<string> { "scenario,method,tests,error,margin,bias,correlation,share_correct" };

foreach (var scenario in Scenario.All)
{
    Console.WriteLine($"{scenario.Name}: {StudentCount} simulated students");
    Console.WriteLine($"  {"",-30}{"error by test 1 to 6",-40}{"bias",7}{"corr.",7}{"correct",9}");
    var students = simulator.CreateStudents(scenario, StudentCount, Seed);
    foreach (var method in Method.All)
    {
        var results = Simulator.Summarize(simulator.RunTests(method, students, Seed), students);
        var last = results[^1];
        var errors = string.Join(" ", results.Select(r => $"{r.Error:0.000}"));
        Console.WriteLine(
            $"  {method.Name,-30}{errors,-40}{last.Bias,7:0.00}{last.Correlation,7:0.00}{results.Average(r => r.ShareCorrect),9:0%}");
        csv.AddRange(results.Select(r =>
            $"\"{scenario.Name}\",\"{method.Name}\",{r.Tests},{r.Error:0.0000},{r.Margin:0.0000},{r.Bias:0.0000},{r.Correlation:0.0000},{r.ShareCorrect:0.0000}"));
    }

    Console.WriteLine();
}

if (args is [var path])
{
    File.WriteAllLines(path, csv);
}

static List<List<Question>> LoadChapters()
{
    using var content = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "courses.json")));
    var id = 0;
    return content.RootElement.EnumerateArray()
        .First(c => c.GetProperty("slug").GetString() == "csharp")
        .GetProperty("chapters").EnumerateArray()
        .Select(chapter => chapter.GetProperty("questions").EnumerateArray()
            .Select(q => new Question
            {
                Id = ++id,
                Key = q.GetProperty("key").GetString()!,
                Text = "",
                Explanation = "",
                Options = q.GetProperty("options").EnumerateArray().Select(o => o.GetString()!).ToList(),
                Difficulty = q.GetProperty("difficulty").GetDouble(),
                ExpectedSeconds = q.GetProperty("expectedSeconds").GetInt32()
            })
            .ToList())
        .ToList();
}
