using EduSystem.Web.Data;
using EduSystem.Web.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace EduSystem.Tests;

/// <summary>An in-memory database filled with the real content files.</summary>
public sealed class TestDatabase : IDbContextFactory<ApplicationDbContext>, IDisposable
{
    public const string UserId = "test-user";

    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly DbContextOptions<ApplicationDbContext> options;

    private TestDatabase()
    {
        connection.Open();
        options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options;
    }

    public static async Task<TestDatabase> CreateAsync()
    {
        var database = new TestDatabase();
        await using var db = database.CreateDbContext();
        await db.Database.MigrateAsync();
        db.Users.Add(new ApplicationUser { Id = UserId, UserName = "student@example.com" });
        await db.SaveChangesAsync();
        await database.SeedAsync();
        return database;
    }

    public async Task SeedAsync()
    {
        await using var db = CreateDbContext();
        await new ContentSeeder(db).SeedAsync(Path.Combine(AppContext.BaseDirectory, "Content"));
    }

    public ApplicationDbContext CreateDbContext() => new(options);

    public void Dispose() => connection.Dispose();
}
