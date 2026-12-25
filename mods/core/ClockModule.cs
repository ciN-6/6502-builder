using System.Collections.Immutable;
using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// The clock module: a small ready-made board plugged into the <see cref="Breadboard"/> by a three-pin connector
/// (GND, +5 V, CLK). Powered, it drives CLK strongly, scheduling its own edges: in run mode a square wave (50 %
/// duty cycle) at the frequency its selector shows, in step mode one clean pulse, without bounce, for each press
/// of its step button. Unpowered, CLK floats. Its grade caps the frequency: 10 Hz at the starting grade.
/// </summary>
/// <remarks>Equipment: the career keeps the grade bought, and places the module at it.</remarks>
public sealed class ClockModule : IChip
{
    /// <summary>The pins of its connector.</summary>
    public const int Gnd = 1, Vcc = 2, Clk = 3;

    /// <summary>Its controls, by index: the frequency selector, the run/step switch (on is step) and the step button.</summary>
    public const int Frequency = 0, StepMode = 1, Step = 2;

    /// <summary>The grades: the starting one, capped at 10 Hz, and the one <em>Assembly</em> makes available, at 500 Hz.</summary>
    public const string Slow = "slow", Fast = "fast";

    /// <summary>How long CLK stays high after a press of the step button, whatever the press lasts: 20 ms.</summary>
    public const long PulseNanoseconds = 20_000_000;

    /// <summary>The frequencies of the selector's positions, in hertz: steps of 1, 2 and 5.</summary>
    public static ImmutableArray<int> Frequencies { get; } = [1, 2, 5, 10, 20, 50, 100, 200, 500];

    /// <summary>Half a period at each position, in nanoseconds.</summary>
    private static readonly ImmutableArray<long> HalfPeriods = [500_000_000, 250_000_000, 100_000_000, 50_000_000, 25_000_000, 10_000_000, 5_000_000, 2_500_000, 1_000_000];

    /// <summary>The data of the part, as its data file <c>parts/clock-module.json</c> declares it.</summary>
    public static PartData Data { get; } = new(
        "core.clock-module",
        "core.part.clock-module",
        [
            new(Gnd, "GND", PinKind.Ground),
            new(Vcc, "+5V", PinKind.Power),
            new(Clk, "CLK", PinKind.PushPull) { EdgeNanoseconds = 100 },
        ],
        new ModulePackage(3),
        new Money(1000),
        grades:
        [
            new GradeData(Slow, "core.part.clock-module.grade.slow", new Money(1000))
            {
                Quantities = [new GradeQuantity("frequency", 10, "Hz")],
                SelectorLimits = [new SelectorLimit("frequency", 4)],
            },
            new GradeData(Fast, "core.part.clock-module.grade.fast", new Money(3000))
            {
                Quantities = [new GradeQuantity("frequency", 500, "Hz")],
            },
        ],
        controls:
        [
            new ControlData("frequency", "core.part.clock-module.frequency", ControlKind.Selector,
                [.. FrequencyKeys()], ClockModuleDrawing.KnobBounds),
            new ControlData("step-mode", "core.part.clock-module.step-mode", ControlKind.Switch, bounds: ClockModuleDrawing.SwitchBounds),
            new ControlData("step", "core.part.clock-module.step", ControlKind.PushButton, bounds: ClockModuleDrawing.ButtonBounds),
        ],
        drawing: new ClockModuleDrawing(),
        isEquipment: true);

    /// <summary>Bumped whenever the edges planned so far no longer hold: events scheduled before carry an older one.</summary>
    private int _epoch;
    private long _halfPeriod;
    private bool _high;
    private bool _pulsing;

    /// <summary>The key of the name of the selector's position for each frequency: <c>core.part.clock-module.frequency.10hz</c>.</summary>
    public static IEnumerable<string> FrequencyKeys()
    {
        foreach (var frequency in Frequencies)
            yield return $"core.part.clock-module.frequency.{frequency}hz";
    }

    /// <summary>
    /// The frequency the module runs at, in hertz, for a selector position at a grade: the position's, capped by
    /// the highest position the grade opens.
    /// </summary>
    public static int FrequencyAt(int position, GradeData? grade) => Frequencies[OpenPosition(position, grade)];

    /// <inheritdoc/>
    public void OnPowerOn(IChipContext context)
    {
        _epoch++;
        _high = false;
        _pulsing = false;
        if (!InStepMode(context))
            Run(context);
    }

    /// <inheritdoc/>
    public void OnInputsChanged(IChipContext context) => context.Drive(Clk, _high ? NetValue.Strong1 : NetValue.Strong0);

    /// <inheritdoc/>
    public void OnControlChanged(IChipContext context, int control)
    {
        if (control == Step)
        {
            // A press in step mode starts a pulse, unless one is under way; releasing does nothing.
            if (!InStepMode(context) || context.Control(Step) == 0 || _pulsing) return;
            _pulsing = true;
            Set(context, high: true);
            context.Schedule(PulseNanoseconds, _epoch);
            return;
        }

        // A new frequency or mode: the edges planned no longer hold.
        _epoch++;
        _pulsing = false;
        if (InStepMode(context))
            Set(context, high: false);
        else
            Run(context);
    }

    /// <inheritdoc/>
    public void OnScheduledEvent(IChipContext context, int eventId)
    {
        if (eventId != _epoch) return;

        if (InStepMode(context))
        {
            _pulsing = false;
            Set(context, high: false);
            return;
        }

        Set(context, !_high);
        context.Schedule(_halfPeriod, _epoch);
    }

    /// <summary>Runs from the level CLK is at: the next edge half a period from now.</summary>
    private void Run(IChipContext context)
    {
        _halfPeriod = HalfPeriods[OpenPosition(context.Control(Frequency), context.Grade)];
        context.Schedule(_halfPeriod, _epoch);
    }

    private void Set(IChipContext context, bool high)
    {
        _high = high;
        context.Drive(Clk, high ? NetValue.Strong1 : NetValue.Strong0);
    }

    private static bool InStepMode(IChipContext context) => context.Control(StepMode) == 1;

    private static int OpenPosition(int position, GradeData? grade)
    {
        var open = grade?.OpenPositions("frequency", HalfPeriods.Length) ?? HalfPeriods.Length;
        return Math.Clamp(position, 0, open - 1);
    }
}
