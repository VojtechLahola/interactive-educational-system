namespace EduSystem.Simulation;

public record Scenario(
    string Name, double GuessChance = 0.25, double DifficultyError = 0.5, double SpeedEffect = 0.3, double Learning = 0)
{
    public const double TimeSpread = 0.4;

    public static readonly Scenario[] All =
    [
        new("Realistic"),
        new("Exact difficulties", DifficultyError: 0),
        new("Time says nothing", SpeedEffect: 0),
        new("Nobody guesses", GuessChance: 0),
        new("Students learn", Learning: 0.2)
    ];
}

public record Method(string Name, bool IsAdaptive, bool UsesTime)
{
    public static readonly Method[] All =
    [
        new("Adaptive with time (the app)", IsAdaptive: true, UsesTime: true),
        new("Adaptive without time", IsAdaptive: true, UsesTime: false),
        new("Random with time", IsAdaptive: false, UsesTime: true),
        new("Random without time", IsAdaptive: false, UsesTime: false)
    ];
}
