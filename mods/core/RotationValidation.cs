using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// The Rotation validation, <c>core.rotation</c>, carried by <em>Assembly</em>: it sends nothing and watches the eight
/// LEDs of port B show <c>$50</c>, then shift one step at a time as <c>ror</c> rotates the accumulator through the
/// carry. Its judge reads every LED of the main build at once (<see cref="IValidation.ReadsEveryCopy"/>), ordered as
/// for Blink. A streak is <see cref="Length"/> steps, two turns; its metric is work units per simulated second.
/// </summary>
public sealed class RotationValidation : IValidation
{
    /// <summary>The id of the validation.</summary>
    public const string ValidationId = "core.rotation";

    /// <summary>How many steps make a streak: two turns of the nine positions.</summary>
    public const int Length = 18;

    /// <inheritdoc/>
    public string Id => ValidationId;

    /// <inheritdoc/>
    public string NameKey => "core.validation.rotation";

    /// <inheritdoc/>
    public string InterfacePart => Led.Data.Id;

    /// <inheritdoc/>
    public bool ReadsEveryCopy => true;

    /// <inheritdoc/>
    public int StreakLength => Length;

    /// <inheritdoc/>
    public IReadOnlyList<Metric> Metrics { get; } = [Metric.WorkUnitsPerSecond];

    /// <inheritdoc/>
    public IJudge CreateJudge() => new RotationJudge();
}

/// <summary>
/// The judge of the Rotation validation. It reads which LEDs are lit, the first LED along the workbench as bit 0, and
/// follows a ring of nine positions: the eight LEDs and the carry, hidden.
/// </summary>
/// <remarks>
/// <para>
/// It needs exactly <see cref="Leds"/> LEDs; with any other count it keeps a gap and never opens a streak. Seeing
/// <c>$50</c> opens one; seeing its reflection, <c>$0A</c>, opens one read the other way along, so the LEDs may be
/// wired in either order. The carry is unknown at the start and fixed by the first step, <c>$28</c> (clear) or
/// <c>$A8</c> (set). A work unit is a correct step of a <c>ror</c> through the carry; read the other way along, a
/// <c>ror</c> looks like a <c>rol</c>, and the way chosen at the start holds for the whole streak. Any other pattern,
/// such as a step skipped or a step the other way, breaks it; a new one opens at the next <c>$50</c>.
/// </para>
/// <para>
/// All eight lines of port B change at once, and every net settles before a chip is called, so the judge never sees a
/// pattern half-changed. It is called once for each LED whose nets changed; a pattern it already saw is ignored.
/// </para>
/// </remarks>
public sealed class RotationJudge : IJudge
{
    /// <summary>How many LEDs it reads.</summary>
    public const int Leds = 8;

    /// <summary>The pattern a streak starts from.</summary>
    public const int Start = 0x50;

    /// <summary>The gaps it keeps: what it compared.</summary>
    public const string LedCountGap = "core.rotation.gap.leds", PatternGap = "core.rotation.gap.pattern";

    private const int None = -1, Unknown = -1;
    private int _last;
    private bool _open;
    private bool _reflected;
    /// <summary>The pattern of the last step, as if read the way the streak started from <see cref="Start"/>.</summary>
    private int _position;
    private int _carry;

    /// <inheritdoc/>
    public void Begin(IJudgeContext context)
    {
        _last = None;
        _open = false;
        if (context.Copies != Leds)
        {
            context.Break(new Gap(LedCountGap, Leds, context.Copies));
            return;
        }
        Observe(context);
    }

    /// <inheritdoc/>
    public void Observe(IJudgeContext context)
    {
        if (context.Copies != Leds) return;

        var pattern = 0;
        for (var led = 0; led < Leds; led++)
        {
            if (Led.IsLit(context.ReadCopy(led, Led.Anode), context.ReadCopy(led, Led.Cathode)))
                pattern |= 1 << led;
        }
        if (pattern == _last) return;
        _last = pattern;

        if (_open)
        {
            var position = _reflected ? Reflect(pattern) : pattern;
            var shifted = _position >> 1;
            var carryIn = position & 0x80;
            if ((position & 0x7F) == shifted && (_carry == Unknown || carryIn == _carry << 7))
            {
                _carry = _position & 1;
                _position = position;
                context.WorkUnit();
                return;
            }
            _open = false;
            var expected = shifted | (_carry == 1 ? 0x80 : 0);
            context.Break(new Gap(PatternGap, _reflected ? Reflect(expected) : expected, pattern));
        }

        if (pattern == Start || Reflect(pattern) == Start)
        {
            _open = true;
            _reflected = pattern != Start;
            _position = Start;
            _carry = Unknown;
            context.StartStreak();
        }
    }

    /// <summary>The pattern read the other way along: bit 0 becomes bit 7.</summary>
    private static int Reflect(int pattern)
    {
        var reflected = 0;
        for (var bit = 0; bit < Leds; bit++)
        {
            if ((pattern >> bit & 1) == 1)
                reflected |= 1 << (Leds - 1 - bit);
        }
        return reflected;
    }
}
