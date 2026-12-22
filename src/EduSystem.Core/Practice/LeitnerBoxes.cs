namespace EduSystem.Core.Practice;

public static class LeitnerBoxes
{
    public const int FirstBox = 1;

    private static readonly int[] WaitingDays = [1, 3, 7, 14];

    // Null means that the question left the last box and is learned.
    public static int? NextBox(int box, bool isCorrect)
    {
        if (!isCorrect)
        {
            return FirstBox;
        }

        return box < WaitingDays.Length ? box + 1 : null;
    }

    public static int DaysToWait(int box) => WaitingDays[box - 1];

    public static DateTime DueAt(int box, DateTime now) => now.Date.AddDays(DaysToWait(box));
}
