using RetroComputer.Modding;

namespace RetroComputer.Simulation.Tests;

/// <summary>Small parts written for the engine's tests, the way a modder would write theirs.</summary>
internal static class TestParts
{
    /// <summary>A bench supply: pin 1 drives a strong 1, pin 2 a strong 0.</summary>
    public static readonly PartData SupplyData = new(
        "test.supply", "test.part.supply",
        [new(1, "+5V", PinKind.PushPull), new(2, "GND", PinKind.PushPull)],
        new ModulePackage(2), new Money(1));

    public static readonly PartData TieData = new(
        "test.tie", "test.part.tie",
        [new(1, "OUT", PinKind.PushPull)],
        new ModulePackage(1), new Money(1));

    /// <summary>A clock source, an off-board module: OUT.</summary>
    public static readonly PartData ClockData = new(
        "test.clock", "test.part.clock",
        [new(1, "OUT", PinKind.PushPull)],
        new ModulePackage(1), new Money(1));

    /// <summary>A probe, an off-board module: IN.</summary>
    public static readonly PartData ProbeData = new(
        "test.probe", "test.part.probe",
        [new(1, "IN", PinKind.Input)],
        new ModulePackage(1), new Money(1));

    /// <summary>An instrument, an off-board module: IN; its reading counts the rising edges it saw.</summary>
    public static readonly PartData EdgeCounterData = new(
        "test.edge-counter", "test.part.edge-counter",
        [new(1, "IN", PinKind.Input)],
        new ModulePackage(1), new Money(1),
        reading: new ReadingLayout([new("edges", ReadingFieldKind.Number, 1)]));

    /// <summary>A part with a bug, an off-board module: IN.</summary>
    public static readonly PartData ThrowerData = new(
        "test.thrower", "test.part.thrower",
        [new(1, "IN", PinKind.Input)],
        new ModulePackage(1), new Money(1));

    /// <summary>An inverter in a 4-pin narrow DIP: A, GND, Y, VCC.</summary>
    public static readonly PartData InverterData = new(
        "test.inverter", "test.part.inverter",
        [new(1, "A", PinKind.Input), new(2, "GND", PinKind.Ground), new(3, "Y", PinKind.PushPull), new(4, "VCC", PinKind.Power)],
        new DipPackage(4, DipWidth.Narrow), new Money(1));

    /// <summary>A D flip-flop in a 6-pin narrow DIP: D, CLK, GND, Q, NC, VCC.</summary>
    public static readonly PartData FlipFlopData = new(
        "test.flip-flop", "test.part.flip-flop",
        [
            new(1, "D", PinKind.Input), new(2, "CLK", PinKind.Input), new(3, "GND", PinKind.Ground),
            new(4, "Q", PinKind.PushPull), new(5, "NC", PinKind.NotConnected), new(6, "VCC", PinKind.Power),
        ],
        new DipPackage(6, DipWidth.Narrow), new Money(1));

    /// <summary>A tie in a two-pin DIP: pin 1 drives, pin 2 is not connected.</summary>
    public static readonly PartData TieDipData = new(
        "test.tie-dip", "test.part.tie-dip",
        [new(1, "OUT", PinKind.PushPull), new(2, "NC", PinKind.NotConnected)],
        new DipPackage(2, DipWidth.Narrow), new Money(1));
}

/// <summary>Drives a strong 1 on pin 1 and a strong 0 on pin 2.</summary>
internal sealed class Supply : IChip
{
    public void OnInputsChanged(IChipContext context)
    {
        context.Drive(1, NetValue.Strong1);
        context.Drive(2, NetValue.Strong0);
    }

    public void OnScheduledEvent(IChipContext context, int eventId) { }
}

/// <summary>Drives OUT with a fixed value.</summary>
internal sealed class Tie(NetValue value) : IChip
{
    public void OnInputsChanged(IChipContext context) => context.Drive(1, value);

    public void OnScheduledEvent(IChipContext context, int eventId) { }
}


/// <summary>Drives Y with the opposite of A, at once; X when A has no level.</summary>
internal sealed class Inverter : IChip
{
    public int PowerOnCalls { get; private set; }

    public int InputsChangedCalls { get; private set; }

    public void OnPowerOn(IChipContext context) => PowerOnCalls++;

    public void OnInputsChanged(IChipContext context)
    {
        InputsChangedCalls++;
        var a = context.Read(1);
        context.Drive(3, a.IsHigh() ? NetValue.Strong0 : a.IsLow() ? NetValue.Strong1 : NetValue.X);
    }

    public void OnScheduledEvent(IChipContext context, int eventId) { }
}

/// <summary>
/// On a rising edge of CLK, latches D and drives it on Q after <see cref="DelayNs"/>. At power-on, Q
/// takes a level drawn from the seed, as a real flip-flop's does.
/// </summary>
internal sealed class FlipFlop : IChip
{
    public const long DelayNs = 10;

    private bool _clockWasHigh;
    private NetValue _latched;

    public void OnPowerOn(IChipContext context)
    {
        _latched = context.Random.NextBoolean() ? NetValue.Strong1 : NetValue.Strong0;
        _clockWasHigh = context.Read(2).IsHigh();
        context.Drive(4, _latched);
    }

    public void OnInputsChanged(IChipContext context)
    {
        var clockIsHigh = context.Read(2).IsHigh();
        if (clockIsHigh && !_clockWasHigh)
        {
            var d = context.Read(1);
            _latched = d.IsHigh() ? NetValue.Strong1 : d.IsLow() ? NetValue.Strong0 : NetValue.X;
            context.Schedule(DelayNs, 0);
        }
        _clockWasHigh = clockIsHigh;
    }

    public void OnScheduledEvent(IChipContext context, int eventId) => context.Drive(4, _latched);
}

/// <summary>A clock source: OUT starts low at power-on and toggles every <see cref="HalfPeriodNs"/>.</summary>
internal sealed class Clock : IChip
{
    public const long HalfPeriodNs = 500;

    private bool _high;

    public void OnPowerOn(IChipContext context)
    {
        _high = false;
        context.Drive(1, NetValue.Strong0);
        context.Schedule(HalfPeriodNs, 0);
    }

    public void OnInputsChanged(IChipContext context) { }

    public void OnScheduledEvent(IChipContext context, int eventId)
    {
        _high = !_high;
        context.Drive(1, _high ? NetValue.Strong1 : NetValue.Strong0);
        context.Schedule(HalfPeriodNs, 0);
    }
}

/// <summary>OUT starts low at power-on and toggles at each of the times given, in order, in nanoseconds since power-on.</summary>
internal sealed class Toggles(params long[] times) : IChip
{
    private bool _high;
    private int _next;

    public void OnPowerOn(IChipContext context)
    {
        (_high, _next) = (false, 0);
        context.Drive(1, NetValue.Strong0);
        context.Schedule(times[0], 0);
    }

    public void OnInputsChanged(IChipContext context) { }

    public void OnScheduledEvent(IChipContext context, int eventId)
    {
        _high = !_high;
        context.Drive(1, _high ? NetValue.Strong1 : NetValue.Strong0);
        if (++_next < times.Length)
            context.Schedule(times[_next] - times[_next - 1], 0);
    }
}

/// <summary>Reads IN every <see cref="PeriodNs"/> from power-on and keeps what it read.</summary>
internal sealed class Probe : IChip
{
    public const long PeriodNs = 10;

    public List<NetValue> Reads { get; } = [];

    public void OnPowerOn(IChipContext context) => context.Schedule(PeriodNs, 0);

    public void OnInputsChanged(IChipContext context) { }

    public void OnScheduledEvent(IChipContext context, int eventId)
    {
        Reads.Add(context.Read(1));
        context.Schedule(PeriodNs, 0);
    }
}

/// <summary>Throws <see cref="Thrown"/> from the entry point it is told to, at the time it is told to.</summary>
internal sealed class Thrower(string where, long atNs = 0) : IChip
{
    public InvalidOperationException Thrown { get; } = new("A part's bug.");

    public int ScheduledEventCalls { get; private set; }

    public void OnPowerOn(IChipContext context)
    {
        if (where == nameof(OnPowerOn)) throw Thrown;
        context.Schedule(atNs, 0);
    }

    public void OnInputsChanged(IChipContext context)
    {
        if (where == nameof(OnInputsChanged)) throw Thrown;
    }

    public void OnScheduledEvent(IChipContext context, int eventId)
    {
        ScheduledEventCalls++;
        if (where == nameof(OnScheduledEvent)) throw Thrown;
        context.Schedule(atNs, 0);
    }
}

/// <summary>A clock whose every half period lasts 100 to 149 ns, drawn from the seed.</summary>
internal sealed class JitteryClock : IChip
{
    private bool _high;

    public void OnPowerOn(IChipContext context) => context.Schedule(100 + context.Random.NextInt32(50), 0);

    public void OnInputsChanged(IChipContext context) { }

    public void OnScheduledEvent(IChipContext context, int eventId)
    {
        _high = !_high;
        context.Drive(1, _high ? NetValue.Strong1 : NetValue.Strong0);
        context.Schedule(100 + context.Random.NextInt32(50), 0);
    }
}
/// <summary>Counts the rising edges on IN in its reading.</summary>
internal sealed class EdgeCounter : IChip
{
    private bool _high;

    public void OnInputsChanged(IChipContext context)
    {
        var high = context.Read(1).IsHigh();
        if (high && !_high)
            context.Reading[0]++;
        _high = high;
    }

    public void OnScheduledEvent(IChipContext context, int eventId) { }
}
