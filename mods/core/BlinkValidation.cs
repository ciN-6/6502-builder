using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// The Blink validation, <c>core.blink</c>, carried by <em>A ROM full of instructions</em>: it sends nothing and watches
/// the eight LEDs of port B alternate between <c>$55</c> and <c>$AA</c>. Its judge reads every LED of the main build at
/// once (<see cref="IValidation.ReadsEveryCopy"/>). A streak is <see cref="Length"/> alternations; its metric is work
/// units per simulated second.
/// </summary>
public sealed class BlinkValidation : IValidation
{
    /// <summary>The id of the validation.</summary>
    public const string ValidationId = "core.blink";

    /// <summary>How many alternations make a streak.</summary>
    public const int Length = 8;

    /// <inheritdoc/>
    public string Id => ValidationId;

    /// <inheritdoc/>
    public string NameKey => "core.validation.blink";

    /// <inheritdoc/>
    public string InterfacePart => Led.Data.Id;

    /// <inheritdoc/>
    public bool ReadsEveryCopy => true;

    /// <inheritdoc/>
    public int StreakLength => Length;

    /// <inheritdoc/>
    public IReadOnlyList<Metric> Metrics { get; } = [Metric.WorkUnitsPerSecond];

    /// <inheritdoc/>
    public IJudge CreateJudge() => new BlinkJudge();
}

/// <summary>
/// The judge of the Blink validation. It reads which LEDs are lit, each from its two pins (<see cref="Led.IsLit"/>), in
/// the order they lie along the workbench: the first LED is bit 0 of a pattern. Either way along, <c>$55</c> reads
/// <c>$AA</c> and back, so the direction does not count.
/// </summary>
/// <remarks>
/// <para>
/// It needs exactly <see cref="Leds"/> LEDs; with any other count it keeps a gap and never opens a streak. A pattern of
/// <c>$55</c> or <c>$AA</c> opens one; a work unit is a correct change from one to the other, every LED turning over.
/// Any other pattern after one of them, such as an LED that did not turn over, breaks the streak; patterns before it,
/// such as the first program's <c>$42</c>, count for nothing.
/// </para>
/// <para>
/// All eight lines of port B change at once, and every net settles before a chip is called, so the judge never sees a
/// pattern half-changed. It is called once for each LED whose nets changed; a pattern it already saw is ignored.
/// </para>
/// </remarks>
public sealed class BlinkJudge : IJudge
{
    /// <summary>How many LEDs it reads.</summary>
    public const int Leds = 8;

    /// <summary>The two patterns it alternates between.</summary>
    public const int Pattern55 = 0x55, PatternAA = 0xAA;

    /// <summary>The gaps it keeps: what it compared.</summary>
    public const string LedCountGap = "core.blink.gap.leds", PatternGap = "core.blink.gap.pattern";

    private const int None = -1;
    private int _last;

    /// <inheritdoc/>
    public void Begin(IJudgeContext context)
    {
        _last = None;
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

        var last = _last;
        _last = pattern;
        if (IsAlternating(pattern))
        {
            if (last == (pattern ^ 0xFF))
                context.WorkUnit();
            else
                context.StartStreak();
        }
        else if (IsAlternating(last))
        {
            context.Break(new Gap(PatternGap, last ^ 0xFF, pattern));
        }
    }

    private static bool IsAlternating(int pattern) => pattern is Pattern55 or PatternAA;
}
