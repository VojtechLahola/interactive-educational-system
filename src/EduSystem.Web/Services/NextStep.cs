using EduSystem.Core.Model;

namespace EduSystem.Web.Services;

public record NextStep(Chapter Chapter, Lesson? Lesson)
{
    public bool IsTest => Lesson is null;

    public static NextStep? Find(List<ChapterProgress> chapters)
    {
        var chapter = chapters.Find(c => c.Status == ChapterStatus.Current)
            ?? chapters.Find(c => c.FirstUnread is not null);
        return chapter is null ? null : new NextStep(chapter.Chapter, chapter.FirstUnread);
    }
}
