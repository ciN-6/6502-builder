namespace RetroComputer.Modding;

/// <summary>
/// The two voltages a pin that acts on an edge crosses: at or under <paramref name="LowVolts"/> it surely reads 0, at or over
/// <paramref name="HighVolts"/> surely 1. Only a pin that declares them is struck by a false pulse (<see cref="IChip.OnFalsePulse"/>).
/// </summary>
/// <param name="LowVolts">The highest voltage still surely read 0; 0 or more.</param>
/// <param name="HighVolts">The lowest voltage surely read 1, above <paramref name="LowVolts"/>.</param>
public sealed record EdgeThresholds(double LowVolts, double HighVolts);

/// <summary>
/// What makes a part a decoupling capacitor: the two passive pins of its leads and how far from a chip it still protects it.
/// It protects a chip while its leads are on the nets of the chip's <see cref="PinKind.Power"/> and <see cref="PinKind.Ground"/>
/// pins, its nearest lead within reach of the nearest pin of the chip, in a straight line.
/// </summary>
/// <param name="FirstPin">The pin of one lead.</param>
/// <param name="SecondPin">The pin of the other.</param>
/// <param name="ReachMils">The farthest it protects, in thousandths of an inch.</param>
public sealed record DecouplingData(int FirstPin, int SecondPin, int ReachMils);

/// <summary>
/// Ground bounce (ADR-0002, Docs/research/parasites-1mhz.md §5): when <see cref="Outputs"/> outputs of one chip go up at the
/// same instant, the chip's own ground jumps, and an output that should stay low gives a short false pulse. The figures are the
/// research's estimates for 8 ns edges, exaggerated where it says so. Nothing here allocates.
/// </summary>
public static class GroundBounce
{
    /// <summary>How many outputs of one chip have to go from 0 to 1 at once; fewer never strike.</summary>
    public const int Outputs = 8;

    /// <summary>The lowest jump a pin that acts on an edge takes for one, in volts.</summary>
    public const double StrikeVolts = 1.5;

    /// <summary>How long the false pulse lasts, in nanoseconds.</summary>
    public const long PulseNanoseconds = 10;

    private const double Bare = 1.9;
    private const double MilsPerMillimetre = 1000 / 25.4;

    /// <summary>
    /// How far the chip's ground jumps, in volts, with the nearest capacitor that protects it
    /// <paramref name="capacitorMils"/> away; <see langword="null"/> with none.
    /// </summary>
    public static double Volts(double? capacitorMils)
    {
        if (capacitorMils is not { } mils) return Bare;

        var millimetres = mils / MilsPerMillimetre;
        return millimetres switch
        {
            <= 0 => 0.36,
            <= 10 => 0.36 + millimetres / 10 * (0.55 - 0.36),
            <= 25 => 0.55 + (millimetres - 10) / 15 * (0.80 - 0.55),
            <= 50 => 0.80 + (millimetres - 25) / 25 * (1.09 - 0.80),
            _ => 1.09,
        };
    }
}
