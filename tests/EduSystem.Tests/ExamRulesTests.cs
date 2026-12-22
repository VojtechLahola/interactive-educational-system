using EduSystem.Core.Exams;
using EduSystem.Core.Model;

namespace EduSystem.Tests;

public class ExamRulesTests
{
    [Theory]
    [InlineData(14, 20, true)]
    [InlineData(13, 20, false)]
    [InlineData(7, 10, true)]
    [InlineData(0, 0, false)]
    public void Exam_is_passed_from_70_percent(int correct, int total, bool expected) =>
        Assert.Equal(expected, ExamRules.IsPassed(correct, total));

    [Fact]
    public void Questions_are_spread_evenly_over_the_chapters()
    {
        for (var seed = 0; seed < 50; seed++)
        {
            var picked = ExamSelection.Pick(CreateQuestions(10, 12, 10, 10, 12, 12), 20, new Random(seed));

            Assert.Equal(20, picked.Select(q => q.Id).Distinct().Count());
            Assert.Equal([3, 3, 3, 3, 4, 4], picked.CountBy(q => q.ChapterId).Select(c => c.Value).Order());
        }
    }

    [Fact]
    public void Every_chapter_has_easy_and_hard_questions()
    {
        for (var seed = 0; seed < 50; seed++)
        {
            var picked = ExamSelection.Pick(CreateQuestions(10, 10, 10, 10, 10, 10), 20, new Random(seed));

            Assert.All(picked.GroupBy(q => q.ChapterId), chapter =>
            {
                Assert.InRange(chapter.Min(q => q.Difficulty), 0, 2);
                Assert.InRange(chapter.Max(q => q.Difficulty), 6, 9);
            });
        }
    }

    [Fact]
    public void Small_chapter_leaves_its_share_to_the_others()
    {
        var picked = ExamSelection.Pick(CreateQuestions(2, 12, 12), 20, new Random(1));

        Assert.Equal([2, 9, 9], picked.CountBy(q => q.ChapterId).Select(c => c.Value).Order());
    }

    [Fact]
    public void Course_with_few_questions_uses_all_of_them() =>
        Assert.Equal(5, ExamSelection.Pick(CreateQuestions(2, 3), 20, new Random(1)).Count);

    [Fact]
    public void Another_exam_has_another_order()
    {
        var questions = CreateQuestions(10, 10);

        Assert.NotEqual(
            ExamSelection.Pick(questions, 20, new Random(1)).Select(q => q.Id),
            ExamSelection.Pick(questions, 20, new Random(2)).Select(q => q.Id));
    }

    [Fact]
    public void Score_counts_unanswered_questions_as_wrong()
    {
        var questions = CreateQuestions(2, 2);
        int?[] selected = [0, 1, 0, null];
        var exam = new Exam
        {
            UserId = "student",
            Answers = questions.Select((q, i) => new ExamAnswer { Question = q, SelectedIndex = selected[i] }).ToList()
        };

        var score = ExamScore.Calculate(exam);

        Assert.Equal((2, 4, 50, false), (score.Correct, score.Total, score.Percent, score.IsPassed));
        Assert.Equal([new ChapterScore("Chapter 1", 1, 2), new ChapterScore("Chapter 2", 1, 2)], score.Chapters);
    }

    private static List<Question> CreateQuestions(params int[] chapterSizes) =>
        chapterSizes.SelectMany((size, i) =>
        {
            var chapter = new Chapter { Id = i + 1, Order = i + 1, Slug = "", Title = $"Chapter {i + 1}", Summary = "" };
            return Enumerable.Range(0, size).Select(n => new Question
            {
                Id = i * 100 + n,
                Key = "",
                ChapterId = chapter.Id,
                Chapter = chapter,
                Text = "",
                Explanation = "",
                Difficulty = n
            });
        }).ToList();
}
