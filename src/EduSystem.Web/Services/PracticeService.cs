using EduSystem.Core.Model;
using EduSystem.Core.Practice;
using EduSystem.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace EduSystem.Web.Services;

public record PracticeOverview(int Ready, List<PlannedDay> Planned);

public record PlannedDay(DateOnly Date, int Count);

public record PracticeOutcome(bool IsCorrect, int? NextBox);

public class PracticeService(IDbContextFactory<ApplicationDbContext> dbFactory, TimeProvider time)
{
    public const int QuestionsPerRound = 10;

    private DateTime Now => time.GetUtcNow().UtcDateTime;

    public async Task<PracticeOverview> GetOverviewAsync(string userId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var dates = await db.ReviewItems.Where(i => i.UserId == userId).Select(i => i.DueAt).ToListAsync();
        var now = Now;
        var planned = dates
            .Where(d => d > now)
            .GroupBy(DateOnly.FromDateTime)
            .OrderBy(g => g.Key)
            .Select(g => new PlannedDay(g.Key, g.Count()))
            .ToList();
        return new PracticeOverview(dates.Count(d => d <= now), planned);
    }

    public async Task<List<Question>> GetReadyQuestionsAsync(string userId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var now = Now;
        return await db.ReviewItems
            .AsNoTracking()
            .Where(i => i.UserId == userId && i.DueAt <= now)
            .OrderBy(i => i.DueAt).ThenBy(i => i.QuestionId)
            .Take(QuestionsPerRound)
            .Include(i => i.Question!.Lesson!.Source)
            .Include(i => i.Question!.Chapter!.Course)
            .Select(i => i.Question!)
            .ToListAsync();
    }

    // Returns null when the question is not due, for example after a second click in another tab.
    public async Task<PracticeOutcome?> SubmitAnswerAsync(string userId, int questionId, int selectedIndex)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        // SQLite locks the database here, so two answers at once cannot both see the question as due.
        await using var transaction = await db.Database.BeginTransactionAsync();
        var now = Now;
        var item = await db.ReviewItems
            .Include(i => i.Question)
            .SingleOrDefaultAsync(i => i.UserId == userId && i.QuestionId == questionId && i.DueAt <= now);
        if (item is null)
        {
            return null;
        }

        var isCorrect = selectedIndex == item.Question!.CorrectIndex;
        var nextBox = LeitnerBoxes.NextBox(item.Box, isCorrect);
        if (nextBox is { } box)
        {
            item.Box = box;
            item.DueAt = LeitnerBoxes.DueAt(box, now);
        }
        else
        {
            db.ReviewItems.Remove(item);
        }

        db.ReviewAnswers.Add(new ReviewAnswer
        {
            UserId = userId,
            QuestionId = questionId,
            IsCorrect = isCorrect,
            AnsweredAt = now
        });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return new PracticeOutcome(isCorrect, nextBox);
    }
}
