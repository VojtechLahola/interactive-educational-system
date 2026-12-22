using EduSystem.Web.Data;
using EduSystem.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EduSystem.Tests;

public class TeacherAccessTests
{
    private const string Email = "student@example.com";

    [Fact]
    public async Task Command_makes_and_removes_a_teacher()
    {
        using var database = await CreateDatabaseAsync();
        var stamp = (await GetUserAsync(database)).SecurityStamp;

        var made = await RunAsync(database, "make-teacher", Email.ToUpper());
        var teacher = await GetUserAsync(database);
        Assert.True(made.IsDone);
        Assert.Contains("is now a teacher", made.Output);
        Assert.True(teacher.IsTeacher);
        Assert.NotEqual(stamp, teacher.SecurityStamp);

        var removed = await RunAsync(database, "remove-teacher", Email);
        var student = await GetUserAsync(database);
        Assert.True(removed.IsDone);
        Assert.False(student.IsTeacher);
        Assert.NotEqual(teacher.SecurityStamp, student.SecurityStamp);
    }

    [Theory]
    [InlineData("There is no account", "make-teacher", "nobody@example.com")]
    [InlineData("Use:", "make-teacher")]
    [InlineData("Use:", "remove-teacher", Email, "more")]
    public async Task Command_explains_what_is_wrong(string message, params string[] args)
    {
        using var database = await CreateDatabaseAsync();

        var (isDone, output) = await RunAsync(database, args);

        Assert.False(isDone);
        Assert.Contains(message, output);
        Assert.False((await GetUserAsync(database)).IsTeacher);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Only_teachers_get_the_claim(bool isTeacher)
    {
        using var database = await CreateDatabaseAsync();
        await using var services = CreateServices(database);
        var user = await GetUserAsync(database);
        user.IsTeacher = isTeacher;

        var principal = await services.GetRequiredService<IUserClaimsPrincipalFactory<ApplicationUser>>().CreateAsync(user);

        Assert.Equal(isTeacher, principal.HasClaim(c => c.Type == TeacherAccess.Claim));
    }

    [Fact]
    public void Every_teacher_page_asks_for_the_policy()
    {
        var pages = typeof(UserClaimsFactory).Assembly.GetTypes()
            .Where(t => t.GetCustomAttributes(typeof(RouteAttribute), false)
                .Cast<RouteAttribute>()
                .Any(r => r.Template.StartsWith("/teacher")))
            .ToList();

        Assert.NotEmpty(pages);
        Assert.All(pages, page => Assert.Contains(
            page.GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>(),
            a => a.Policy == TeacherAccess.Policy));
    }

    private static async Task<TestDatabase> CreateDatabaseAsync()
    {
        var database = await TestDatabase.CreateAsync();
        await using var db = database.CreateDbContext();
        var user = await db.Users.SingleAsync();
        user.NormalizedUserName = user.NormalizedEmail = Email.ToUpper();
        user.Email = Email;
        await db.SaveChangesAsync();
        return database;
    }

    private static async Task<(bool IsDone, string Output)> RunAsync(TestDatabase database, params string[] args)
    {
        await using var services = CreateServices(database);
        var output = new StringWriter();
        var isDone = await new TeacherCommand(services.GetRequiredService<UserManager<ApplicationUser>>(), output).RunAsync(args);
        return (isDone, output.ToString());
    }

    private static ServiceProvider CreateServices(TestDatabase database)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(database.CreateDbContext());
        services.AddIdentityCore<ApplicationUser>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddClaimsPrincipalFactory<UserClaimsFactory>();
        return services.BuildServiceProvider();
    }

    private static async Task<ApplicationUser> GetUserAsync(TestDatabase database)
    {
        await using var db = database.CreateDbContext();
        return await db.Users.AsNoTracking().SingleAsync();
    }
}
