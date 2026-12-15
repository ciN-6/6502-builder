namespace RetroComputer.Modding.Testing.Tests;

/// <summary>Small parts written for the tests, the way a modder would write theirs.</summary>
internal static class TestParts
{
    public static readonly PartData InverterData = new(
        "test.inverter",
        "test.part.inverter",
        [new(1, "A", PinKind.Input), new(2, "Y", PinKind.PushPull)],
        new ModulePackage(2),
        new Money(10));

    public static readonly PartData FlipFlopData = new(
        "test.flip-flop",
        "test.part.flip-flop",
        [new(1, "D", PinKind.Input), new(2, "CLK", PinKind.Input), new(3, "Q", PinKind.PushPull)],
        new ModulePackage(3),
        new Money(20));

    /// <summary>A memory of four bytes, erased to <c>$A5</c>, whose chip puts the byte its two inputs select on its outputs.</summary>
    public static readonly PartData TinyRomData = new(
        "test.tiny-rom",
        "test.part.tiny-rom",
        [new(1, "A0", PinKind.Input), new(2, "A1", PinKind.Input), .. Enumerable.Range(0, 8).Select(bit => new PinData(3 + bit, $"D{bit}", PinKind.PushPull))],
        new ModulePackage(10),
        new Money(10),
        content: new ContentData(4, erased: 0xA5));

    public static readonly PartData TieData = new(
        "test.tie",
        "test.part.tie",
        [new(1, "OUT", PinKind.PushPull)],
        new ModulePackage(1),
        new Money(1));

    /// <summary>A switch driving OUT, powered from VCC and GND, at a grade that sets how high it drives.</summary>
    public static readonly PartData SwitchData = new(
        "test.switch",
        "test.part.switch",
        [new(1, "GND", PinKind.Ground), new(2, "VCC", PinKind.Power), new(3, "OUT", PinKind.PushPull)],
        new ModulePackage(3),
        new Money(1),
        grades: [new("weak", "test.grade.weak", new Money(1)), new("strong", "test.grade.strong", new Money(2))],
        controls: [new ControlData("on", "test.control.on", ControlKind.Switch)]);

    /// <summary>A resistor, with no chip: two leads joined by a resistance.</summary>
    public static readonly PartData ResistorData = new(
        "test.resistor",
        "test.part.resistor",
        [new(1, "1", PinKind.Passive), new(2, "2", PinKind.Passive)],
        new TwoLeadPackage(),
        new Money(1),
        resistors: [new RetroComputer.Modding.ResistorData(1, 2, 1000)]);

    /// <summary>A push-button, with no chip: legs 1 and 4, and 2 and 3, always joined; both pairs while it is pressed.</summary>
    public static readonly PartData ButtonData = new(
        "test.button",
        "test.part.button",
        [new(1, "1", PinKind.Passive), new(2, "2", PinKind.Passive), new(3, "3", PinKind.Passive), new(4, "4", PinKind.Passive)],
        new DipPackage(4, DipWidth.Narrow),
        new Money(1),
        controls: [new ControlData("press", "test.control.press", ControlKind.PushButton)],
        contacts: [new ContactData([1, 4]), new ContactData([2, 3]), new ContactData([1, 2], "press")]);

    /// <summary>An instrument that counts the rising edges on IN in its reading, and keeps the last level it saw.</summary>
    public static readonly PartData CounterData = new(
        "test.counter",
        "test.part.counter",
        [new(1, "IN", PinKind.Input)],
        new ModulePackage(1),
        new Money(1),
        reading: new ReadingLayout([new("edges", ReadingFieldKind.Number, 1), new("level", ReadingFieldKind.Number, 1)]));

    public static readonly PartData TriggerData = new(
        "test.trigger",
        "test.part.trigger",
        [new(1, "GO", PinKind.Input)],
        new ModulePackage(1),
        new Money(1));
}

/// <summary>Drives Y with the opposite of A, at once; X when A has no level.</summary>
internal sealed class Inverter : IChip
{
    public int InputsChangedCalls { get; private set; }

    public void OnInputsChanged(IChipContext context)
    {
        InputsChangedCalls++;
        var a = context.Read(1);
        context.Drive(2, a.IsHigh() ? NetValue.Strong0 : a.IsLow() ? NetValue.Strong1 : NetValue.X);
    }

    public void OnScheduledEvent(IChipContext context, int eventId) { }
}

/// <summary>On a rising edge of CLK, latches D and drives it on Q after <see cref="DelayNs"/>.</summary>
internal sealed class FlipFlop : IChip
{
    public const long DelayNs = 10;

    private bool _clockWasHigh;
    private NetValue _latched;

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

    public void OnScheduledEvent(IChipContext context, int eventId) => context.Drive(3, _latched);
}

/// <summary>Drives OUT with a fixed value.</summary>
/// <summary>The chip of <see cref="TestParts.TinyRomData"/>: the byte at the address on A0–A1, on D0–D7.</summary>
internal sealed class TinyRom : IChip
{
    public void OnInputsChanged(IChipContext context)
    {
        var address = (context.Read(1).IsHigh() ? 1 : 0) | (context.Read(2).IsHigh() ? 2 : 0);
        var value = context.Content[address];
        for (var bit = 0; bit < 8; bit++)
            context.Drive(3 + bit, (value >> bit & 1) != 0 ? NetValue.Strong1 : NetValue.Strong0);
    }

    public void OnScheduledEvent(IChipContext context, int eventId) { }
}

internal sealed class Tie(NetValue value) : IChip
{
    public void OnInputsChanged(IChipContext context) => context.Drive(1, value);

    public void OnScheduledEvent(IChipContext context, int eventId) { }
}

/// <summary>When GO rises, schedules one event per entry of its plan and logs each event as it arrives.</summary>
internal sealed class Trigger((long DelayNs, int EventId)[] plan, List<(long Time, int EventId)> log) : IChip
{
    private bool _wasHigh;

    public void OnInputsChanged(IChipContext context)
    {
        var isHigh = context.Read(1).IsHigh();
        if (isHigh && !_wasHigh)
        {
            foreach (var (delay, id) in plan)
                context.Schedule(delay, id);
        }
        _wasHigh = isHigh;
    }

    public void OnScheduledEvent(IChipContext context, int eventId) => log.Add((context.Now, eventId));
}

/// <summary>Draws from the seeded source on each placement call and each event, then schedules the next event.</summary>
internal sealed class Dice(List<ulong> draws) : IChip
{
    public void OnInputsChanged(IChipContext context)
    {
        if (draws.Count == 0)
            Roll(context);
    }

    public void OnScheduledEvent(IChipContext context, int eventId) => Roll(context);

    private void Roll(IChipContext context)
    {
        draws.Add(context.Random.NextUInt64());
        context.Schedule(1, 0);
    }
}

/// <summary>Drives OUT high while its switch is on, strongly at the grade "strong", weakly otherwise; low while off.</summary>
internal sealed class Switch : IChip
{
    public List<int> ControlsChanged { get; } = [];

    public void OnInputsChanged(IChipContext context) => Drive(context);

    public void OnControlChanged(IChipContext context, int control)
    {
        ControlsChanged.Add(control);
        Drive(context);
    }

    public void OnScheduledEvent(IChipContext context, int eventId) { }

    private static void Drive(IChipContext context)
    {
        var strong = context.Grade?.Id == "strong";
        context.Drive(3, context.Control(0) == 1 ? (strong ? NetValue.Strong1 : NetValue.Weak1) : (strong ? NetValue.Strong0 : NetValue.Weak0));
    }
}

/// <summary>Counts the rising edges on IN in its reading's <c>edges</c>, and writes the level it saw in <c>level</c>.</summary>
internal sealed class Counter : IChip
{
    public void OnInputsChanged(IChipContext context)
    {
        var high = context.Read(1).IsHigh() ? 1 : 0;
        var reading = context.Reading;
        if (high == 1 && reading[1] == 0)
            reading[0]++;
        reading[1] = high;
    }

    public void OnScheduledEvent(IChipContext context, int eventId) { }
}
