namespace RetroComputer.Modding;

/// <summary>
/// The overload of one element of a part that declares a maximum current (<see cref="PartData.MaxAmperes"/>), and when it
/// burns out, so the engine and the part test bench share the rule. Above the limit it grows by (current ÷ limit − 1) per
/// simulated second; at 1 the element burns out. It never goes down (ADR-0002).
/// </summary>
/// <remarks>The current is constant between two calls to <see cref="Follow"/>, so the instant is exact. Allocates nothing once made.</remarks>
public sealed class ElementOverload
{
    /// <summary>The instant of what never comes: <see cref="BurnsAt"/> while the current is within the limit.</summary>
    public const long Never = long.MaxValue;

    private const double NanosecondsPerSecond = 1e9;

    /// <summary>What rounding may add to the time left, in nanoseconds, far under one: it must not cost a whole nanosecond more.</summary>
    private const double Rounding = 0.01;

    private readonly double _maxAmperes;
    private double _sum;
    private double _perSecond;
    private long _since;

    /// <param name="maxAmperes">The current above which it grows, in amperes.</param>
    /// <exception cref="ArgumentOutOfRangeException">The current is not more than 0, or not finite.</exception>
    public ElementOverload(double maxAmperes)
    {
        _maxAmperes = CheckLimit(maxAmperes, nameof(maxAmperes));
    }

    /// <summary>When the element burns out if its current stays as it is, in simulated nanoseconds; <see cref="Never"/> while within its limit.</summary>
    public long BurnsAt { get; private set; } = Never;

    /// <summary>The current through the element is this one from now on, whichever way it goes.</summary>
    /// <returns>Whether <see cref="BurnsAt"/> changed.</returns>
    public bool Follow(double amperes, long now)
    {
        var perSecond = Math.Max(0, Math.Abs(amperes) / _maxAmperes - 1);
        if (perSecond == _perSecond) return false;

        _sum = At(now);
        _since = now;
        _perSecond = perSecond;
        var before = BurnsAt;
        BurnsAt = Never;
        if (perSecond > 0)
        {
            var left = Math.Max(0, Math.Ceiling((1 - _sum) / perSecond * NanosecondsPerSecond - Rounding));
            if (left < Never - now)
                BurnsAt = now + (long)left;
        }
        return BurnsAt != before;
    }

    /// <summary>The overload at an instant no earlier than the last call to <see cref="Follow"/>, from 0 to 1.</summary>
    public double At(long now) => Math.Min(1, _sum + _perSecond * (now - _since) / NanosecondsPerSecond);

    internal static double CheckLimit(double value, string parameter) =>
        value > 0 && double.IsFinite(value)
            ? value
            : throw new ArgumentOutOfRangeException(parameter, value, "A limit is more than 0 and finite.");
}
