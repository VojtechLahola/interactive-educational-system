using EduSystem.Web.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace EduSystem.Tests;

public class ProgressServiceTests
{
    [Fact]
    public async Task Second_save_keeps_the_first_date()
    {
        using var database = await TestDatabase.CreateAsync();
        await using var db = database.CreateDbContext();
        var lessonId = await db.Lessons.Select(l => l.Id).FirstAsync();
        var firstTime = new DateTime(2026, 5, 4, 10, 30, 0, DateTimeKind.Utc);

        await MarkAsync(firstTime);
        await MarkAsync(firstTime.AddDays(1));

        var read = await db.LessonReads.SingleAsync();
        Assert.Equal(TestDatabase.UserId, read.UserId);
        Assert.Equal(lessonId, read.LessonId);
        Assert.Equal(firstTime, read.ReadAt);

        Task MarkAsync(DateTime now) =>
            new ProgressService(database, new FixedTime(now)).MarkAsReadAsync(TestDatabase.UserId, lessonId);
    }

    [Fact]
    public async Task State_tells_the_page_when_a_lesson_is_read()
    {
        using var database = await TestDatabase.CreateAsync();
        await using var db = database.CreateDbContext();
        var lessonId = await db.Lessons.Select(l => l.Id).FirstAsync();
        var state = CreateState(database);
        var changes = 0;
        state.Changed += () => changes++;

        await state.MarkAsync(TestDatabase.UserId, lessonId);

        Assert.True(state.IsRead(lessonId));
        Assert.False(state.HasFailed(lessonId));
        Assert.Equal(1, changes);
    }

    [Fact]
    public async Task State_remembers_a_failed_save()
    {
        using var database = await TestDatabase.CreateAsync();
        const int missingLesson = -1;
        var state = CreateState(database);

        await state.MarkAsync(TestDatabase.UserId, missingLesson);

        Assert.True(state.HasFailed(missingLesson));
        Assert.False(state.IsRead(missingLesson));
    }

    private static ReadingState CreateState(TestDatabase database) =>
        new(new ProgressService(database, TimeProvider.System), NullLogger<ReadingState>.Instance);

    private class FixedTime(DateTime now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
