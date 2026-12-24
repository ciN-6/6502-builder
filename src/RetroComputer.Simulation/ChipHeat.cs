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
    public static long BurnsAt(double heat, int pins, long now)
    {
        var target = TargetPerPin * pins;
        if (pins == 0 || target <= 1) return Never;
        if (heat >= 1) return now;

        var left = Math.Max(0, Math.Ceiling(TimeConstantNanoseconds * Math.Log((target - heat) / (target - 1)) - Rounding));
        return left < Never - now ? now + (long)left : Never;
    }
}
