using EduSystem.Core.Model;
using EduSystem.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace EduSystem.Tests;

public class SearchServiceTests
{
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("nothinglikethis")]
    [InlineData("loop nothinglikethis")]
    public async Task Finds_nothing_without_a_match(string query)
    {
        using var database = await TestDatabase.CreateAsync();

        Assert.Empty(await new SearchService(database).SearchAsync(query));
    }

    [Fact]
    public async Task Ignores_case_and_needs_every_word()
    {
        using var database = await TestDatabase.CreateAsync();
        await AddCourseAsync(database, isAvailable: true);

        var group = Assert.Single(await new SearchService(database).SearchAsync("ZEBRA  crossing"));

        Assert.Equal("Animals", group.Title);
        Assert.Equal(["Zebra crossing", "Points", "Code"], group.Results.Select(r => r.Title));
    }

    [Fact]
    public async Task Shows_the_line_that_matches()
    {
        using var database = await TestDatabase.CreateAsync();
        await AddCourseAsync(database, isAvailable: true);

        var results = (await new SearchService(database).SearchAsync("zebra"))[0].Results;

        Assert.Equal(("A zebra at the crossing.", false), (results[1].Excerpt, results[1].IsCode));
        Assert.Equal(("zebra.Cross(crossing);", true), (results[2].Excerpt, results[2].IsCode));
        Assert.Equal("learn/test/animals/code", results[2].Url);
    }

    [Fact]
    public async Task Starts_the_line_near_a_late_match()
    {
        using var database = await TestDatabase.CreateAsync();
        await AddCourseAsync(database, isAvailable: true);

        var results = (await new SearchService(database).SearchAsync("giraffe"))[0].Results;

        Assert.Equal("… a very tall giraffe.", results[0].Excerpt);
    }

    [Fact]
    public async Task Skips_courses_that_are_not_available()
    {
        using var database = await TestDatabase.CreateAsync();
        await AddCourseAsync(database, isAvailable: false);

        Assert.Empty(await new SearchService(database).SearchAsync("zebra"));
    }

    [Fact]
    public async Task Names_the_course_when_results_come_from_more_than_one()
    {
        using var database = await TestDatabase.CreateAsync();
        await AddCourseAsync(database, isAvailable: true);

        var groups = await new SearchService(database).SearchAsync("foreach");

        Assert.StartsWith("C#: ", groups[0].Title);
        Assert.Equal("Test: Animals", groups[^1].Title);

        var single = await new SearchService(database).SearchAsync("zebra");
        Assert.Equal("Animals", single[0].Title);
    }

    [Fact]
    public async Task Keeps_a_title_match_when_there_are_too_many_results()
    {
        using var database = await TestDatabase.CreateAsync();
        await AddCourseAsync(database, isAvailable: true);

        var groups = await new SearchService(database).SearchAsync("ss");

        Assert.Equal(20, groups.Sum(g => g.Results.Count));
        Assert.Contains(groups[^1].Results, r => r.Title == "Zebra crossing");
    }

    private static async Task AddCourseAsync(TestDatabase database, bool isAvailable)
    {
        await using var db = database.CreateDbContext();
        var source = await db.Sources.FirstAsync();
        db.Courses.Add(new Course
        {
            Slug = "test", Name = "Test", ShortName = "T", Description = "",
            IsAvailable = isAvailable, Order = 99,
            Chapters =
            [
                new Chapter
                {
                    Slug = "animals", Title = "Animals", Summary = "",
                    Lessons =
                    [
                        CreateLesson("Code", 1, [], ["  zebra.Cross(crossing);", "foreach"]),
                        CreateLesson("Points", 2, ["Nothing here.", "A zebra at the crossing."], []),
                        CreateLesson("Zebra crossing", 3, ["Black and white.", "Behind all of the other animals is a very tall giraffe."], [])
                    ]
                }
            ]
        });
        await db.SaveChangesAsync();

        Lesson CreateLesson(string title, int order, List<string> points, List<string> code) => new()
        {
            Slug = title.ToLower().Replace(' ', '-'), Title = title, Quote = "", Order = order,
            SourceId = source.Id, Points = points, CodeLines = code
        };
    }
}
