namespace EduSystem.Simulation;

/// <summary>Assumptions about how the simulated students behave.</summary>
/// <param name="GuessChance">Chance that a student who does not know the answer guesses it.</param>
/// <param name="DifficultyError">
/// How far the real difficulty of a question is from the difficulty in the content files (standard deviation).
/// </param>
/// <param name="SpeedEffect">How much faster students answer questions that are easy for them, 0 is not at all.</param>
/// <param name="Learning">How much the real level rises between two chapters.</param>
public record Scenario(
    string Name, double GuessChance = 0.25, double DifficultyError = 0.5, double SpeedEffect = 0.3, double Learning = 0)
{
    /// <summary>Random spread of answer times.</summary>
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

/// <summary>One way of running the tests.</summary>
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
