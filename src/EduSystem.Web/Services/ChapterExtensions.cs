using EduSystem.Core.Model;

namespace EduSystem.Web.Services;

public static class ChapterExtensions
{
    public static string GetTitle(this Chapter chapter, bool withCourse) =>
        withCourse ? $"{chapter.Course!.Name}: {chapter.Title}" : chapter.Title;
}
