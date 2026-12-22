using EduSystem.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace EduSystem.Web.Services;

public class ProgressService(IDbContextFactory<ApplicationDbContext> dbFactory, TimeProvider time)
{
    public async Task MarkAsReadAsync(string userId, int lessonId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var readAt = time.GetUtcNow().UtcDateTime;

        // The same lesson can be open in two tabs, so the first save has to win.
        await db.Database.ExecuteSqlAsync(
            $"INSERT INTO LessonReads (UserId, LessonId, ReadAt) VALUES ({userId}, {lessonId}, {readAt}) ON CONFLICT DO NOTHING");
    }
}
