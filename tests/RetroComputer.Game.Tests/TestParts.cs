using RetroComputer.Modding;

namespace RetroComputer.Game.Tests;

/// <summary>Small parts written for the rules layer's tests, registered as the mod loader will register real ones.</summary>
internal static class TestParts
{
    /// <summary>A small board: holes <c>a1</c> to <c>a4</c> on one strip, <c>b1</c> to <c>b4</c> on another, <c>c1</c> joined to nothing.</summary>
    public static readonly PartData Board = new(
        "test.board", "test.part.board", [], new BoardPackage(), new Money(500),
        holes:
        [
            new("a1", 0, 0), new("a2", 100, 0), new("a3", 200, 0), new("a4", 300, 0),
            new("b1", 0, 100), new("b2", 100, 100), new("b3", 200, 100), new("b4", 300, 100),
            new("c1", 0, 200),
        ],
        holeGroups: [new(["a1", "a2", "a3", "a4"]), new(["b1", "b2", "b3", "b4"])]);

    /// <summary>
    /// A board with two grades: standard keeps <see cref="Board"/>'s style of strip <c>a1</c> to <c>a2</c>; powered replaces the holes with a
    /// strip <c>a1</c> to <c>a3</c>, a + rail <c>p1</c>, <c>p2</c> held at 5 V and a - rail <c>n1</c>, <c>n2</c> held at ground.
    /// </summary>
    public static readonly PartData PoweredBoard = new(
        "test.powered-board", "test.part.powered-board", [], new BoardPackage(), new Money(500),
        grades:
        [
            new GradeData("standard", "test.grade.standard", new Money(500)),
            new GradeData("powered", "test.grade.powered", new Money(1200))
            {
                Holes = [new("a1", 0, 0), new("a2", 100, 0), new("a3", 200, 0), new("p1", 0, 300), new("p2", 100, 300), new("n1", 0, 400), new("n2", 100, 400)],
                HoleGroups = [new(["a1", "a2", "a3"]), new(["p1", "p2"]) { Level = HoleLevel.FiveVolts }, new(["n1", "n2"]) { Level = HoleLevel.Ground }],
            },
        ],
        holes: [new("a1", 0, 0), new("a2", 100, 0)],
        holeGroups: [new(["a1", "a2"])]);

    /// <summary>
    /// <see cref="PoweredBoard"/> with its powered grade a supply (1 A, 3 A shorted): its rails <c>p1</c>, <c>p2</c> at 5 V and
    /// <c>n1</c>, <c>n2</c> at ground burn it out when they are joined.
    /// </summary>
    public static readonly PartData SuppliedBoard = new(
        "test.supplied-board", "test.part.supplied-board", [], new BoardPackage(), new Money(500),
        grades:
        [
            new GradeData("standard", "test.grade.standard", new Money(500)),
            new GradeData("powered", "test.grade.powered", new Money(1200))
            {
                Holes = [new("a1", 0, 0), new("a2", 100, 0), new("a3", 200, 0), new("p1", 0, 300), new("p2", 100, 300), new("n1", 0, 400), new("n2", 100, 400)],
                HoleGroups = [new(["a1", "a2", "a3"]), new(["p1", "p2"]) { Level = HoleLevel.FiveVolts }, new(["n1", "n2"]) { Level = HoleLevel.Ground }],
                Supply = new SupplyData("test.supply.supplied-board", 1, 3),
            },
        ],
        holes: [new("a1", 0, 0), new("a2", 100, 0)],
        holeGroups: [new(["a1", "a2"])]);

    /// <summary>A wire: no pins of its own; its ends plug into holes or onto pins. The contract has no wire package yet.</summary>
    public static readonly PartData Wire = new("test.wire", "test.part.wire", [], new BoardPackage(), new Money(10));

    /// <summary>A cable of three conductors: no pins of its own; each end is a row of three plugs.</summary>
    public static readonly PartData Cable = new("test.cable", "test.part.cable", [], new WirePackage(3), new Money(30));

    /// <summary>Drives OUT high, in a two-pin DIP: OUT, NC.</summary>
    public static readonly PartData High = new(
        "test.high", "test.part.high",
        [new(1, "OUT", PinKind.PushPull), new(2, "NC", PinKind.NotConnected)],
        new DipPackage(2, DipWidth.Narrow), new Money(100));

    /// <summary>Drives OUT low, an off-board module.</summary>
    public static readonly PartData Low = new(
        "test.low", "test.part.low",
        [new(1, "OUT", PinKind.PushPull)],
        new ModulePackage(1), new Money(100));

    /// <summary>Drives Y with the opposite of A, in a two-pin DIP: A, Y.</summary>
    public static readonly PartData Inverter = new(
        "test.inverter", "test.part.inverter",
        [new(1, "A", PinKind.Input), new(2, "Y", PinKind.PushPull)],
        new DipPackage(2, DipWidth.Narrow), new Money(100));

    /// <summary>Drives eight pins with bits drawn from the seed at power-on, then toggles them each microsecond.</summary>
    public static readonly PartData Noise = new(
        "test.noise", "test.part.noise",
        [.. Enumerable.Range(1, 8).Select(pin => new PinData(pin, $"Q{pin}", PinKind.PushPull))],
        new ModulePackage(8), new Money(100));

    /// <summary>A part that throws when its input goes high: IN.</summary>
    public static readonly PartData Thrower = new(
        "test.thrower", "test.part.thrower",
        [new(1, "IN", PinKind.Input)],
        new ModulePackage(1), new Money(100));

    /// <summary>A part with grades and a selector of three positions.</summary>
    public static readonly PartData Knob = new(
        "test.knob", "test.part.knob",
        [new(1, "OUT", PinKind.PushPull)],
        new ModulePackage(1), default,
        grades: [new("cheap", "test.grade.cheap", new Money(100)), new("good", "test.grade.good", new Money(300))],
        controls: [new ControlData("mode", "test.control.mode", ControlKind.Selector, ["test.mode.a", "test.mode.b", "test.mode.c"])]);

    /// <summary>
    /// Equipment with a selector of three positions, its basic grade opening only the first two, and a push-button:
    /// OUT drives the selector's position, strongly at the pro grade, and goes high while the button is held.
    /// </summary>
    public static readonly PartData Lever = new(
        "test.lever", "test.part.lever",
        [new(1, "OUT", PinKind.PushPull)],
        new ModulePackage(1), default,
        grades:
        [
            new("basic", "test.grade.basic", new Money(100)) { SelectorLimits = [new SelectorLimit("level", 2)] },
            new("pro", "test.grade.pro", new Money(900)),
        ],
        controls:
        [
            new ControlData("level", "test.control.level", ControlKind.Selector, ["test.level.0", "test.level.1", "test.level.2"]),
            new ControlData("push", "test.control.push", ControlKind.PushButton),
        ],
        isEquipment: true);

    /// <summary>A part with a knob of 101 positions that starts at 40, and a switch.</summary>
    public static readonly PartData Trimmer = new(
        "test.trimmer", "test.part.trimmer",
        [new(1, "OUT", PinKind.PushPull)],
        new ModulePackage(1), new Money(250),
        controls:
        [
            new ControlData("angle", "test.control.angle", ControlKind.Knob, knobPositions: 101, initialValue: 40),
            new ControlData("on", "test.control.on", ControlKind.Switch),
        ]);

    /// <summary>An instrument with no pins whose reading counts the microseconds since its power-on, after a marker 7.</summary>
    public static readonly PartData Meter = new(
        "test.meter", "test.part.meter", [], new BoardPackage(), new Money(100),
        reading: new ReadingLayout([new("marker", ReadingFieldKind.Number, 1), new("ticks", ReadingFieldKind.Number, 1)]));

    /// <summary>A resistor, with no chip, whose leads reach one pin pitch apart at most.</summary>
    public static readonly PartData Resistor = new(
        "test.resistor", "test.part.resistor", [new(1, "1", PinKind.Passive), new(2, "2", PinKind.Passive)],
        new TwoLeadPackage(maxSpan: 1), new Money(10), resistors: [new ResistorData(1, 2, 1000)]);

    /// <summary>
    /// Two lights side by side with no chip, between two leads: a dim one that stands anything, and a backlight that takes
    /// 60 mA from 5 V and stands 40, so burns out after 2 s.
    /// </summary>
    public static readonly PartData Lights = new(
        "test.lights", "test.part.lights", [new(1, "A", PinKind.Passive), new(2, "K", PinKind.Passive)],
        new TwoLeadPackage(maxSpan: 1), new Money(10),
        analogElements: [new OneWayElementData(1, 2, 2, 3000), new OneWayElementData(1, 2, 2, 50) { NameKey = "test.element.backlight", MaxAmperes = 0.04 }]);

    /// <summary>A memory of four bytes, erased to <c>$FF</c>, in a two-pin DIP, driving OUT from bit 0 of its first byte.</summary>
    public static readonly PartData Memory = new(
        "test.memory", "test.part.memory",
        [new(1, "OUT", PinKind.PushPull), new(2, "NC", PinKind.NotConnected)],
        new DipPackage(2, DipWidth.Narrow), new Money(100), content: new ContentData(4));

    /// <summary>A memory of four bytes in a four-pin DIP: too many pins for <see cref="Programmer"/>'s socket.</summary>
    public static readonly PartData WideMemory = new(
        "test.wide-memory", "test.part.wide-memory",
        [.. Enumerable.Range(1, 4).Select(pin => new PinData(pin, $"NC{pin}", PinKind.NotConnected))],
        new DipPackage(4, DipWidth.Narrow), new Money(100), content: new ContentData(4));

    /// <summary>Equipment with no pins and a socket for a narrow two-pin DIP, pin 1 at (100, 300): a programmer.</summary>
    public static readonly PartData Programmer = new(
        "test.programmer", "test.part.programmer", [], new HeaderPackage(500, 400, []), new Money(100),
        isEquipment: true, socket: new SocketData(2, DipWidth.Narrow, 100, 300));

    /// <summary>A lamp with no pins, lit a quarter of each microsecond: its brightness, a visual channel, averages 0.25.</summary>
    public static readonly PartData Lamp = new(
        "test.lamp", "test.part.lamp", [], new BoardPackage(), new Money(10), visualChannels: [new VisualChannelData("brightness")]);

    /// <summary>A flag driving its one pin high while its switch is on, low otherwise.</summary>
    public static readonly PartData Flag = new(
        "test.flag", "test.part.flag", [new(1, "OUT", PinKind.PushPull)], new ModulePackage(1), new Money(10),
        controls: [new ControlData("on", "test.control.on", ControlKind.Switch)]);

    /// <summary>A pin two elements of 1 kΩ pull: one to 0 V, the other to 5 V while the switch is on, so 2.5 V then.</summary>
    public static readonly PartData Gauge = new(
        "test.gauge", "test.part.gauge", [new(1, "OUT", PinKind.Analog)], new ModulePackage(1), new Money(10),
        controls: [new ControlData("on", "test.control.on", ControlKind.Switch)],
        analogElements: [new SourceElementData(1, 0.001, 0), new SourceElementData(1, 0.001, 0)]);

    /// <summary>A processor with no pins and an assembler, <see cref="HexAssembler"/>.</summary>
    public static readonly PartData Processor = new(
        "test.processor", "test.part.processor", [], new BoardPackage(), new Money(100), assembler: new HexAssembler());

    /// <summary>An instrument with two probes, its four ends the pins 1 to 4: tip and ground, twice.</summary>
    public static readonly PartData Analyser = new(
        "test.analyser", "test.part.analyser",
        [new(1, "TIP1", PinKind.Passive), new(2, "GND1", PinKind.Passive), new(3, "TIP2", PinKind.Passive), new(4, "GND2", PinKind.Passive)],
        new HeaderPackage(1000, 600, [new PinHeader(100, 500, HeaderDirection.Across, [1, 2, 3, 4])]), new Money(100),
        probes: [new ProbeData("one", "test.probe.one", 1, 2), new ProbeData("two", "test.probe.two", 3, 4)]);

    public static PartRegistry Registry()
    {
        var registry = new PartRegistry();
        registry.Register(Board);
        registry.Register(PoweredBoard);
        registry.Register(SuppliedBoard);
        registry.Register(Wire);
        registry.Register(Cable);
        registry.Register(High, () => new Tie(NetValue.Strong1));
        registry.Register(Low, () => new Tie(NetValue.Strong0));
        registry.Register(Inverter, () => new InverterChip());
        registry.Register(Noise, () => new NoiseChip());
        registry.Register(Thrower, () => new ThrowerChip());
        registry.Register(Knob, () => new Tie(NetValue.Strong0));
        registry.Register(Lever, () => new LeverChip());
        registry.Register(Trimmer, () => new Tie(NetValue.Strong0));
        registry.Register(Resistor);
        registry.Register(Lights);
        registry.Register(Meter, () => new MeterChip());
        registry.Register(Memory, () => new MemoryChip());
        registry.Register(WideMemory);
        registry.Register(Programmer);
        registry.Register(Lamp, () => new LampChip());
        registry.Register(Flag, () => new FlagChip());
        registry.Register(Gauge, () => new GaugeChip());
        registry.Register(Processor);
        registry.Register(Analyser, () => new Tie(NetValue.Z));
        return registry;
    }

    /// <summary>A career with a few copies of each test part.</summary>
    public static Career Career()
    {
        var career = new Career(new Money(10_000));
        career.Inventory.Add(Board.Id, 2);
        career.Inventory.Add(PoweredBoard.Id, "standard", 1);
        career.Inventory.Add(PoweredBoard.Id, "powered", 2);
        career.Inventory.Add(SuppliedBoard.Id, "powered", 1);
        career.Inventory.Add(Wire.Id, 10);
        career.Inventory.Add(High.Id, 2);
        career.Inventory.Add(Low.Id, 2);
        career.Inventory.Add(Inverter.Id, 2);
        career.Inventory.Add(Noise.Id, 1);
        career.Inventory.Add(Thrower.Id, 1);
        career.Inventory.Add(Knob.Id, "good", 1);
        career.Inventory.Add(Resistor.Id, 2);
        career.Inventory.Add(Trimmer.Id, 3);
        career.Inventory.Add(Lights.Id, 2);
        career.Inventory.Add(Analyser.Id, 1);
        return career;
    }
}

/// <summary>The chip of <see cref="TestParts.Memory"/>: OUT is bit 0 of its first byte.</summary>
internal sealed class MemoryChip : IChip
{
    public void OnInputsChanged(IChipContext context) =>
        context.Drive(1, (context.Content[0] & 1) != 0 ? NetValue.Strong1 : NetValue.Strong0);

    public void OnScheduledEvent(IChipContext context, int eventId) { }
}

internal sealed class Tie(NetValue value) : IChip
{
    public void OnInputsChanged(IChipContext context) => context.Drive(1, value);

    public void OnScheduledEvent(IChipContext context, int eventId) { }
}

internal sealed class InverterChip : IChip
{
    public void OnInputsChanged(IChipContext context)
    {
        var a = context.Read(1);
        context.Drive(2, a.IsHigh() ? NetValue.Strong0 : a.IsLow() ? NetValue.Strong1 : NetValue.X);
    }

    public void OnScheduledEvent(IChipContext context, int eventId) { }
}

internal sealed class NoiseChip : IChip
{
    private int _bits;

    public void OnPowerOn(IChipContext context)
    {
        _bits = context.Random.NextInt32(256);
        context.Schedule(1000, 0);
    }

    public void OnInputsChanged(IChipContext context) => Drive(context);

    public void OnScheduledEvent(IChipContext context, int eventId)
    {
        _bits ^= 1 << context.Random.NextInt32(8);
        Drive(context);
        context.Schedule(1000, 0);
    }

    private void Drive(IChipContext context)
    {
        for (var pin = 1; pin <= 8; pin++)
            context.Drive(pin, (_bits & (1 << (pin - 1))) != 0 ? NetValue.Strong1 : NetValue.Strong0);
    }
}

internal sealed class ThrowerChip : IChip
{
    public void OnInputsChanged(IChipContext context)
    {
        if (context.Read(1).IsHigh())
            throw new InvalidOperationException("A part's bug.");
    }

    public void OnScheduledEvent(IChipContext context, int eventId) { }
}

/// <summary>Drives OUT high while its selector is past its first position or its button is held.</summary>
internal sealed class LeverChip : IChip
{
    public void OnInputsChanged(IChipContext context) => Drive(context);

    public void OnControlChanged(IChipContext context, int control) => Drive(context);

    public void OnScheduledEvent(IChipContext context, int eventId) { }

    private static void Drive(IChipContext context) =>
        context.Drive(1, context.Control(0) > 0 || context.Control(1) == 1 ? NetValue.Strong1 : NetValue.Strong0);
}

/// <summary>Writes 7 in its reading's marker at power-on, then counts each microsecond in its ticks.</summary>
internal sealed class MeterChip : IChip
{
    public void OnPowerOn(IChipContext context)
    {
        context.Reading[0] = 7;
        context.Reading[1] = 0;
        context.Schedule(1000, 0);
    }

    public void OnInputsChanged(IChipContext context) { }

    public void OnScheduledEvent(IChipContext context, int eventId)
    {
        context.Reading[1]++;
        context.Schedule(1000, 0);
    }
}

/// <summary>Lit for 250 ns at the start of each microsecond since its power-on.</summary>
internal sealed class LampChip : IChip
{
    public void OnPowerOn(IChipContext context) => context.Schedule(0, 1);

    public void OnInputsChanged(IChipContext context) { }

    public void OnScheduledEvent(IChipContext context, int eventId)
    {
        context.SetVisual(0, eventId);
        context.Schedule(eventId == 1 ? 250 : 750, 1 - eventId);
    }
}

/// <summary>Drives OUT high while its switch is on.</summary>
internal sealed class FlagChip : IChip
{
    public void OnInputsChanged(IChipContext context) => Drive(context);

    public void OnScheduledEvent(IChipContext context, int eventId) { }

    public void OnControlChanged(IChipContext context, int control) => Drive(context);

    private static void Drive(IChipContext context) => context.Drive(1, context.Control(0) == 1 ? NetValue.Strong1 : NetValue.Strong0);
}

/// <summary>Sets its first element to 5 V while its switch is on.</summary>
internal sealed class GaugeChip : IChip
{
    public void OnInputsChanged(IChipContext context) => context.SetElement(0, 0.001, context.Control(0) == 1 ? 5 : 0);

    public void OnScheduledEvent(IChipContext context, int eventId) { }

    public void OnControlChanged(IChipContext context, int control) => OnInputsChanged(context);
}

/// <summary>
/// The assembler of <see cref="TestParts.Processor"/>: each line is an address and bytes in hex, <c>8000 A9 42</c>; a
/// blank line writes nothing, and anything that is not hex is an error, <c>test.asm.error</c>, where it starts. Every
/// address is a <see cref="SegmentKind.Label"/>, every byte a <see cref="SegmentKind.Number"/>.
/// </summary>
internal sealed class HexAssembler : IAssembler
{
    public const string ErrorKey = "test.asm.error";

    public AssemblerResult Assemble(string source)
    {
        var written = new SortedDictionary<int, byte>();
        var lines = new List<AddressLine>();
        var errors = new List<AssemblerError>();
        var segments = new List<SourceSegment>();
        var number = 0;
        foreach (var text in source.Replace("\r\n", "\n").Split('\n'))
        {
            number++;
            var column = 1;
            int? address = null;
            var count = 0;
            foreach (var word in text.Split(' '))
            {
                if (word.Length > 0)
                {
                    if (!int.TryParse(word, System.Globalization.NumberStyles.AllowHexSpecifier, null, out var value))
                    {
                        errors.Add(new AssemblerError(ErrorKey, number, column, [TextArgument.Raw("text", word)]));
                        segments.Add(new SourceSegment(number, column, word.Length, SegmentKind.Error));
                    }
                    else if (address is null)
                    {
                        address = value;
                        segments.Add(new SourceSegment(number, column, word.Length, SegmentKind.Label));
                    }
                    else
                    {
                        written[address.Value + count++] = (byte)value;
                        segments.Add(new SourceSegment(number, column, word.Length, SegmentKind.Number));
                    }
                }
                column += word.Length + 1;
            }
            if (address is { } start && count > 0)
                lines.Add(new AddressLine(start, count, number));
        }
        if (errors.Count > 0 || written.Count == 0)
            return new AssemblerResult(0, [], errors.Count > 0 ? [] : lines, errors, segments);
        var origin = written.Keys.First();
        var bytes = new byte[written.Keys.Last() - origin + 1];
        foreach (var (at, value) in written)
            bytes[at - origin] = value;
        return new AssemblerResult(origin, bytes, lines, [], segments);
    }
}
