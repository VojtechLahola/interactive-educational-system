using EduSystem.Core.Model;

namespace EduSystem.Core.Exams;

public static class ExamSelection
{
    public static List<Question> Pick(IEnumerable<Question> questions, int count, Random random)
    {
        var chapters = questions
            .GroupBy(q => q.ChapterId)
            .Select(g => g.OrderBy(q => q.Difficulty).ToArray())
            .ToArray();
        // The chapters at the front get one more question when the count cannot be divided evenly.
        random.Shuffle(chapters);

        var shares = ShareOut(chapters, count);
        var picked = chapters.SelectMany((chapter, i) => PickMixed(chapter, shares[i], random)).ToArray();
        random.Shuffle(picked);
        return [.. picked];
    }

    private static int[] ShareOut(Question[][] chapters, int count)
    {
        var shares = new int[chapters.Length];
        var left = Math.Min(count, chapters.Sum(c => c.Length));
        for (var i = 0; left > 0; i = (i + 1) % chapters.Length)
        {
            if (shares[i] < chapters[i].Length)
            {
                shares[i]++;
                left--;
            }
        }

        return shares;
    }

    // Takes one question from every part of the chapter, from the easiest part to the hardest.
    private static IEnumerable<Question> PickMixed(Question[] sorted, int count, Random random)
    {
        for (var i = 0; i < count; i++)
        {
            var start = i * sorted.Length / count;
            var end = (i + 1) * sorted.Length / count;
            yield return sorted[random.Next(start, end)];
        }
    }
}
