using RetroComputer.Modding;

namespace RetroComputer.Simulation;

/// <summary>
/// The Heat of a chip, the same values for every chip, a mod's included (game values: the datasheets publish none). It is a
/// gauge from 0 to 1 that relaxes exponentially towards <see cref="TargetPerPin"/> times the number of pins in conflict, and
/// towards 0 with none; at 1 the chip burns out. The time constant makes one pin in permanent conflict burn the chip out
/// in <see cref="OnePinSeconds"/>.
/// </summary>
public static class ChipHeat
{
    /// <summary>The instant of what never comes.</summary>
    public const long Never = long.MaxValue;

    /// <summary>What the gauge tends to for each pin in conflict.</summary>
    public const double TargetPerPin = 4;

    /// <summary>How long one pin in permanent conflict takes to burn a chip out, in simulated seconds.</summary>
    public const double OnePinSeconds = 10;

    /// <summary>The time constant of the relaxation, in nanoseconds: about 34.8 s, so that 4 × (1 − e^(−10 s ÷ it)) is 1.</summary>
    public static readonly double TimeConstantNanoseconds = OnePinSeconds * 1e9 / Math.Log(TargetPerPin / (TargetPerPin - 1));

    /// <summary>What rounding may add to the time left, in nanoseconds, far under one: it must not cost a whole nanosecond more.</summary>
    private const double Rounding = 0.01;

    /// <summary>Whether a part heats: a part in a DIP package with outputs, and a chip of its own. No other part has any Heat.</summary>
    public static bool Heats(PartData data, IChip? chip)
    {
        if (chip is null || data.Package is not DipPackage) return false;
        foreach (var pin in data.Pins)
        {
            if (pin.Kind is PinKind.PushPull or PinKind.TriState or PinKind.OpenDrain or PinKind.Bidirectional)
                return true;
        }
        return false;
    }

    /// <summary>When a chip at <paramref name="heat"/> at <paramref name="now"/> burns out with <paramref name="pins"/> in conflict from now on.</summary>
    public static long BurnsAt(double heat, int pins, long now) => ReachesAt(1, heat, pins, now);

    /// <summary>
    /// When a chip at <paramref name="heat"/> at <paramref name="now"/> reaches the Heat <paramref name="level"/> (from 0 to 1) with
    /// <paramref name="pins"/> in conflict from now on; <see cref="Never"/> when it tends to less than that, or to it only.
    /// </summary>
    public static long ReachesAt(double level, double heat, int pins, long now)
    {
        var target = TargetPerPin * pins;
        if (pins == 0 || target <= level) return Never;
        if (heat >= level) return now;

        var left = Math.Max(0, Math.Ceiling(TimeConstantNanoseconds * Math.Log((target - heat) / (target - level)) - Rounding));
        return left < Never - now ? now + (long)left : Never;
    }
}

/// <summary>
/// What the Heat a chip reached leaves it with, the same for every chip, a mod's included: a step from 0 (healthy) to
/// <see cref="Steps"/>, which only goes up, and at each step the share of the changes of level its outputs are given
/// that come out inverted.
/// </summary>
public static class ChipDamage
{
    /// <summary>The highest step: the one a chip that survived a burn-out keeps.</summary>
    public const int Steps = 3;

    /// <summary>The Heat that makes a chip go up to a step: 25, 50 and 75 %.</summary>
    public static double HeatOfStep(int step) => 0.25 * step;

    /// <summary>The step a chip that reached <paramref name="heat"/> is at, 0 under 25 %.</summary>
    public static int StepOf(double heat) => heat >= 0.75 ? 3 : heat >= 0.5 ? 2 : heat >= 0.25 ? 1 : 0;

    /// <summary>The share of the changes of level that come out inverted at a step, in percent: 0, 1, 5 and 15.</summary>
    public static int Percent(int step) => step switch { 1 => 1, 2 => 5, 3 => 15, _ => 0 };
}
