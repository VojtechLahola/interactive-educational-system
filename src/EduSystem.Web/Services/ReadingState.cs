using System.Data.Common;

namespace EduSystem.Web.Services;

// Connects the interactive parts of the lesson page, which share one circuit.
public class ReadingState(ProgressService progress, ILogger<ReadingState> logger)
{
    private readonly HashSet<int> readLessons = [];
    private int? failedLesson;

    public event Action? Changed;

    public bool IsRead(int lessonId) => readLessons.Contains(lessonId);
    public bool HasFailed(int lessonId) => failedLesson == lessonId;

    public async Task MarkAsync(string userId, int lessonId)
    {
        try
        {
            await progress.MarkAsReadAsync(userId, lessonId);
            readLessons.Add(lessonId);
            failedLesson = null;
        }
        catch (DbException exception)
        {
            logger.LogError(exception, "Lesson {LessonId} could not be marked as read.", lessonId);
            failedLesson = lessonId;
        }

        Changed?.Invoke();
    }
}
