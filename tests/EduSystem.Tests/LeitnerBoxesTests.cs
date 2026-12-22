using EduSystem.Core.Practice;

namespace EduSystem.Tests;

public class LeitnerBoxesTests
{
    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 3)]
    [InlineData(3, 4)]
    [InlineData(4, null)]
    public void Correct_answer_moves_to_the_next_box(int box, int? expected) =>
        Assert.Equal(expected, LeitnerBoxes.NextBox(box, isCorrect: true));

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    public void Wrong_answer_moves_back_to_the_first_box(int box) =>
        Assert.Equal(LeitnerBoxes.FirstBox, LeitnerBoxes.NextBox(box, isCorrect: false));

    [Theory]
    [InlineData(1, "2026-12-31")]
    [InlineData(2, "2027-01-02")]
    [InlineData(3, "2027-01-06")]
    [InlineData(4, "2027-01-13")]
    public void Question_is_due_from_the_start_of_the_day(int box, string expected)
    {
        var lateEvening = new DateTime(2026, 12, 30, 23, 50, 0, DateTimeKind.Utc);

        Assert.Equal(DateTime.Parse(expected), LeitnerBoxes.DueAt(box, lateEvening));
    }
}
