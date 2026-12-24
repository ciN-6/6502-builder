using System.Collections.Immutable;

namespace RetroComputer.Presentation.Instruments;

/// <summary>
/// What the positions of the oscilloscope's controls stand for. The part's own figures, repeated here because the view
/// models do not see the mod; a test holds the two alike.
/// </summary>
public static class OscilloscopeScales
{
    /// <summary>How many columns a capture has, and how many divisions the screen has across and up.</summary>
    public const int Columns = 500, DivisionsAcross = 10, DivisionsUp = 8;

    public const double VoltsPerLevelStep = 0.05, DivisionsPerPositionStep = 0.1;

    /// <summary>The last positions of the channels' position knobs, of the trigger's level and of its position.</summary>
    public const int LastPosition = 80, LastLevel = 100, LastTriggerPosition = 100;

    public static ImmutableArray<long> NanosecondsPerDivision { get; } =
    [
        1, 2, 5, 10, 20, 50, 100, 200, 500,
        1_000, 2_000, 5_000, 10_000, 20_000, 50_000, 100_000, 200_000, 500_000,
        1_000_000, 2_000_000, 5_000_000,
    ];

    public static ImmutableArray<double> VoltsPerDivision { get; } = [0.5, 1, 2, 5];
}
