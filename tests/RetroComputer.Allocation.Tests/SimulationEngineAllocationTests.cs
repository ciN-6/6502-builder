using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Simulation;

namespace RetroComputer.Allocation.Tests;

public sealed class SimulationEngineAllocationTests
{
    /// <summary>The ids of the part driving the clock that short circuits at each edge, and of the one holding it low, in the first test.</summary>
    private const int Shorted = 8, HeldLow = 7;

    private static readonly PartData SupplyData = new(
        "test.supply", "test.part.supply",
        [new(1, "+5V", PinKind.PushPull), new(2, "GND", PinKind.PushPull)],
        new ModulePackage(2), new Money(1));

    private static readonly PartData ModuleData = new(
        "test.module", "test.part.module",
        [new(1, "IO", PinKind.Bidirectional)],
        new ModulePackage(1), new Money(1));

    private static readonly PartData InverterData = new(
        "test.inverter", "test.part.inverter",
        [new(1, "A", PinKind.Input), new(2, "GND", PinKind.Ground), new(3, "Y", PinKind.PushPull), new(4, "VCC", PinKind.Power)],
        new DipPackage(4, DipWidth.Narrow), new Money(1));

    private static readonly PartData FlipFlopData = new(
        "test.flip-flop", "test.part.flip-flop",
        [
            new(1, "D", PinKind.Input), new(2, "CLK", PinKind.Input), new(3, "GND", PinKind.Ground),
            new(4, "Q", PinKind.PushPull), new(5, "NC", PinKind.NotConnected), new(6, "VCC", PinKind.Power),
        ],
        new DipPackage(6, DipWidth.Narrow), new Money(1));

    /// <summary>
    /// The engine's loop and the context it hands chips allocate nothing: on a breadboard, a divider by
    /// two (a clock, a flip-flop powered from the rails, an inverter), a probe reading a floating strip
    /// and a short circuit starting at each edge of a second clock run for thousands of events, read and reported,
    /// with the allocation counter unchanged.
    /// </summary>
    [Fact]
    public void Simulation_events_do_not_allocate()
    {
        const int board = 1, supply = 2, clock = 3, flipFlop = 4, inverter = 5, probe = 6, low = HeldLow, shorted = Shorted;
        var circuit = new Circuit(
            [
                new CircuitPart(board, Breadboard.Data, null),
                new CircuitPart(supply, SupplyData, new Supply()),
                new CircuitPart(clock, ModuleData, new Clock()),
                new CircuitPart(flipFlop, FlipFlopData, new FlipFlop(), Dip(6, board, column: 20)),
                new CircuitPart(inverter, InverterData, new Inverter(), Dip(4, board, column: 30)),
                new CircuitPart(probe, ModuleData, new Probe()),
                new CircuitPart(low, ModuleData, new Low()),
                new CircuitPart(shorted, ModuleData, new Clock()),
            ],
            [
                // A cable of two conductors carries the supply's two pins to the top rails.
                new CircuitWire(1, [CircuitPoint.AtPin(supply, 1), CircuitPoint.AtPin(supply, 2)], [Hole(board, "tp1"), Hole(board, "tn1")]),
                Wire(3, Hole(board, "tp20"), Hole(board, "a20")),
                Wire(4, Hole(board, "tn22"), Hole(board, "j22")),
                Wire(5, Hole(board, "tp30"), Hole(board, "a30")),
                Wire(6, Hole(board, "tn31"), Hole(board, "j31")),
                Wire(7, CircuitPoint.AtPin(clock, 1), Hole(board, "j21")),
                Wire(8, Hole(board, "a22"), Hole(board, "j30")),
                Wire(9, Hole(board, "a31"), Hole(board, "j20")),
                Wire(10, CircuitPoint.AtPin(probe, 1), Hole(board, "a60")),
                Wire(11, CircuitPoint.AtPin(low, 1), Hole(board, "a45")),
                Wire(12, CircuitPoint.AtPin(shorted, 1), Hole(board, "e45")),
            ]);
        var engine = new SimulationEngine(seed: 5);
        engine.Load(circuit);
        Slice(engine);

        var eventsBefore = engine.EventCount;
        var shorts = 0;
        var conflictBefore = engine.ConflictNanoseconds(shorted, 1);
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var slice = 0; slice < 100; slice++)
            shorts += Slice(engine);
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.True(engine.EventCount - eventsBefore > 10_000, $"{engine.EventCount - eventsBefore} events");
        // The short flickers all along, and is one short: nothing more is reported.
        var inConflict = engine.ConflictNanoseconds(shorted, 1) - conflictBefore;
        Assert.True(inConflict > 250_000, $"{inConflict} ns in conflict");
        Assert.Equal(0, shorts);
        Assert.False(engine.IsStopped);
        Assert.Equal(0, after - before);
    }

    private static readonly PartData HotChipData = new(
        "test.hot-chip", "test.part.hot-chip",
        [new(1, "OUT", PinKind.PushPull), new(2, "NC", PinKind.NotConnected)],
        new DipPackage(2, DipWidth.Narrow), new Money(1));

    /// <summary>
    /// The Heat of a chip allocates nothing while nothing burns out: a chip in a DIP drives a strong 1 at each edge of its clock
    /// against a module holding the net low, so its pin goes in and out of conflict thousands of times and its Heat rises
    /// and falls, read at each slice, without the allocation counter moving.
    /// </summary>
    [Fact]
    public void The_heat_of_a_chip_does_not_allocate_while_nothing_burns_out()
    {
        const int chip = 2, low = 3;
        var circuit = new Circuit(
            [
                new CircuitPart(1, Breadboard.Data, null),
                new CircuitPart(chip, HotChipData, new Clock()),
                new CircuitPart(low, ModuleData, new Low()),
            ],
            [
                Wire(1, CircuitPoint.AtPin(chip, 1), Hole(1, "a7")),
                Wire(2, CircuitPoint.AtPin(low, 1), Hole(1, "e7")),
            ]);
        var engine = new SimulationEngine(seed: 5);
        engine.Load(circuit);
        engine.Advance(10_000);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var heat = 0.0;
        for (var slice = 0; slice < 100; slice++)
        {
            engine.Advance(10_000);
            heat = engine.Heat(chip);
            _ = engine.IsWholeBurnt(chip);
            _ = engine.StateFingerprint();
            engine.ClearReports();
        }
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.True(heat > 0, $"heat {heat}");
        Assert.False(engine.IsWholeBurnt(chip));
        Assert.Equal(0, after - before);
    }

    /// <summary>
    /// A damaged chip allocates nothing either: a chip damaged at its third step drives a strong 1 at each edge of its clock
    /// against a module holding the net low, so each change of level it asks for draws from the seed whether the inverse comes out,
    /// thousands of times, with its Heat and step read at each slice, without the allocation counter moving.
    /// </summary>
    [Fact]
    public void A_damaged_chip_drawing_its_errors_from_the_seed_does_not_allocate()
    {
        const int chip = 2, low = 3;
        var circuit = new Circuit(
            [
                new CircuitPart(1, Breadboard.Data, null),
                new CircuitPart(chip, HotChipData, new Clock(), Damage: 3),
                new CircuitPart(low, ModuleData, new Low()),
            ],
            [
                Wire(1, CircuitPoint.AtPin(chip, 1), Hole(1, "a7")),
                Wire(2, CircuitPoint.AtPin(low, 1), Hole(1, "e7")),
            ]);
        var engine = new SimulationEngine(seed: 5);
        engine.Load(circuit);
        engine.Advance(10_000);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var step = 0;
        for (var slice = 0; slice < 100; slice++)
        {
            engine.Advance(10_000);
            step = engine.Damage(chip);
            _ = engine.Heat(chip);
            _ = engine.StateFingerprint();
            engine.ClearReports();
        }
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(3, step);
        Assert.Equal(0, after - before);
    }

    private static readonly PartData ResistorData = new(
        "test.resistor", "test.part.resistor",
        [new(1, "1", PinKind.Passive), new(2, "2", PinKind.Passive)],
        new TwoLeadPackage(), new Money(1), resistors: [new ResistorData(1, 2, 1000)]);

    private static readonly PartData ButtonData = new(
        "test.button", "test.part.button",
        [new(1, "1", PinKind.Passive), new(2, "2", PinKind.Passive), new(3, "3", PinKind.Passive), new(4, "4", PinKind.Passive)],
        new DipPackage(4, DipWidth.Narrow), new Money(1),
        controls: [new ControlData("press", "test.control.press", ControlKind.PushButton)],
        contacts: [new ContactData([1, 4]), new ContactData([2, 3]), new ContactData([1, 2], "press")]);

    /// <summary>
    /// Resistors and contacts allocate nothing either: an inverter whose input a resistor pulls up, a clock pulling it
    /// down through a second resistor in series and a push-button to ground pressed and released between slices.
    /// </summary>
    [Fact]
    public void Resistors_and_a_button_pressed_while_running_do_not_allocate()
    {
        const int board = 1, supply = 2, clock = 3, inverter = 4, pullUp = 5, series = 6, button = 7;
        var circuit = new Circuit(
            [
                new CircuitPart(board, Breadboard.Data, null),
                new CircuitPart(supply, SupplyData, new Supply()),
                new CircuitPart(clock, ModuleData, new Clock()),
                new CircuitPart(inverter, InverterData, new Inverter(), Dip(4, board, column: 30)),
                new CircuitPart(pullUp, ResistorData, null, [new(1, board, "a25"), new(2, board, "g30")]),
                new CircuitPart(series, ResistorData, null, [new(1, board, "h30"), new(2, board, "a35")]),
                new CircuitPart(button, ButtonData, null, Dip(4, board, column: 40)),
            ],
            [
                Wire(11, CircuitPoint.AtPin(supply, 1), Hole(board, "tp1")),
                Wire(12, CircuitPoint.AtPin(supply, 2), Hole(board, "tn1")),
                Wire(13, Hole(board, "tp25"), Hole(board, "b25")),
                Wire(14, Hole(board, "tp30"), Hole(board, "a30")),
                Wire(15, Hole(board, "tn31"), Hole(board, "j31")),
                Wire(17, CircuitPoint.AtPin(clock, 1), Hole(board, "b35")),
                Wire(18, Hole(board, "i30"), Hole(board, "j40")),
                Wire(19, Hole(board, "tn41"), Hole(board, "a41")),
            ]);
        var engine = new SimulationEngine(seed: 5);
        engine.Load(circuit);
        Press(engine, button);

        var eventsBefore = engine.EventCount;
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var slice = 0; slice < 100; slice++)
            Press(engine, button);
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.True(engine.EventCount - eventsBefore > 1_000, $"{engine.EventCount - eventsBefore} events");
        Assert.False(engine.IsStopped);
        Assert.Equal(0, after - before);
    }

    /// <summary>
    /// Supplies allocate nothing while nothing burns out: a powered breadboard and a power module hold the rails the right way,
    /// and a push-button short circuits them for one slice and releases them for the next, each time the short starts and ends
    /// the supplies follow the current they carry, and their overload is read, without the allocation counter moving.
    /// </summary>
    [Fact]
    public void Supplies_following_a_short_do_not_allocate_while_nothing_burns_out()
    {
        const int board = 1, module = 2, button = 3;
        var powered = Breadboard.Data.Grade(Breadboard.PoweredGradeId);
        var circuit = new Circuit(
            [
                new CircuitPart(board, Breadboard.Data, null, Grade: powered),
                new CircuitPart(module, PowerModule.Data, new PowerModule()),
                new CircuitPart(button, ButtonData, null),
            ],
            [
                Wire(1, CircuitPoint.AtPin(module, 1), Hole(board, "bp1")),
                Wire(2, CircuitPoint.AtPin(module, 2), Hole(board, "bn1")),
                Wire(3, CircuitPoint.AtPin(button, 1), Hole(board, "tp3")),
                Wire(4, CircuitPoint.AtPin(button, 2), Hole(board, "tn3")),
            ]);
        var engine = new SimulationEngine(seed: 5);
        engine.Load(circuit);
        engine.SetControl(button, 0, 1);
        engine.Advance(10_000);
        engine.SetControl(button, 0, 0);
        engine.Advance(10_000);

        var overload = 0.0;
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var slice = 0; slice < 100; slice++)
        {
            engine.SetControl(button, 0, 1);
            engine.Advance(10_000);
            overload = engine.SupplyOverload(board);
            engine.SetControl(button, 0, 0);
            engine.Advance(10_000);
            _ = engine.SupplyOverload(module);
            _ = engine.IsWholeBurnt(board);
            _ = engine.StateFingerprint();
            engine.ClearReports();
        }
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.True(overload > 0, $"overload {overload}");
        Assert.False(engine.IsWholeBurnt(board) || engine.IsWholeBurnt(module));
        Assert.Equal(0, after - before);
    }

    /// <summary>A slice with the button pressed, then one with it released.</summary>
    private static void Press(SimulationEngine engine, int button)
    {
        engine.SetControl(button, 0, 1);
        Slice(engine);
        engine.SetControl(button, 0, 0);
        Slice(engine);
    }

    /// <summary>
    /// One slice of simulation as the logic loop runs it: advance, read, take the reports. Returns how
    /// many short circuits started. No xUnit assertion here: they allocate.
    /// </summary>
    private static int Slice(SimulationEngine engine)
    {
        engine.Advance(10_000);
        _ = engine.Read(Hole(1, "b22"));
        _ = engine.StateFingerprint();
        // The pins in conflict, as the logic loop takes them for each snapshot: both sides of the short at each edge.
        Span<bool> conflicts = stackalloc bool[1];
        for (var part = HeldLow; part <= Shorted; part++)
        {
            _ = engine.TakePinConflicts(part, conflicts);
            _ = engine.IsInConflict(part, 1);
            _ = engine.ConflictNanoseconds(part, 1);
        }
        var shorts = 0;
        foreach (var report in engine.Reports)
        {
            if (report.Kind != SimulationReportKind.ShortCircuit)
                throw new InvalidOperationException($"Unexpected report: {report.Kind}.");
            shorts++;
        }
        engine.ClearReports();
        return shorts;
    }

    private static CircuitPoint Hole(int board, string hole) => CircuitPoint.AtHole(board, hole);

    private static CircuitWire Wire(int id, CircuitPoint from, CircuitPoint to) => new(id, from, to);

    /// <summary>A DIP across the groove, pin 1 at row f of the column.</summary>
    private static PlantedPin[] Dip(int pins, int board, int column)
    {
        var planted = new PlantedPin[pins];
        for (var pin = 1; pin <= pins; pin++)
            planted[pin - 1] = new PlantedPin(pin, board, pin <= pins / 2 ? $"f{column + pin - 1}" : $"e{column + pins - pin}");
        return planted;
    }

    private sealed class Supply : IChip
    {
        public void OnInputsChanged(IChipContext context)
        {
            context.Drive(1, NetValue.Strong1);
            context.Drive(2, NetValue.Strong0);
        }

        public void OnScheduledEvent(IChipContext context, int eventId) { }
    }

    private sealed class Low : IChip
    {
        public void OnInputsChanged(IChipContext context) => context.Drive(1, NetValue.Strong0);

        public void OnScheduledEvent(IChipContext context, int eventId) { }
    }

    private sealed class Clock : IChip
    {
        private bool _high;

        public void OnPowerOn(IChipContext context) => context.Schedule(500, 0);

        public void OnInputsChanged(IChipContext context) { }

        public void OnScheduledEvent(IChipContext context, int eventId)
        {
            _high = !_high;
            context.Drive(1, _high ? NetValue.Strong1 : NetValue.Strong0);
            context.Schedule(500 + context.Random.NextInt32(3), 0);
        }
    }

    private sealed class Probe : IChip
    {
        public int Highs { get; private set; }

        public void OnPowerOn(IChipContext context) => context.Schedule(10, 0);

        public void OnInputsChanged(IChipContext context) { }

        public void OnScheduledEvent(IChipContext context, int eventId)
        {
            if (context.Read(1).IsHigh()) Highs++;
            context.Schedule(10, 0);
        }
    }

    private sealed class Inverter : IChip
    {
        public void OnInputsChanged(IChipContext context)
        {
            var a = context.Read(1);
            context.Drive(3, a.IsHigh() ? NetValue.Strong0 : a.IsLow() ? NetValue.Strong1 : NetValue.X);
        }

        public void OnScheduledEvent(IChipContext context, int eventId) { }
    }

    private sealed class FlipFlop : IChip
    {
        private bool _clockWasHigh;
        private NetValue _latched;

        public void OnPowerOn(IChipContext context)
        {
            _latched = context.Random.NextBoolean() ? NetValue.Strong1 : NetValue.Strong0;
            context.Drive(4, _latched);
        }

        public void OnInputsChanged(IChipContext context)
        {
            var clockIsHigh = context.Read(2).IsHigh();
            if (clockIsHigh && !_clockWasHigh)
            {
                _latched = context.Read(1).IsHigh() ? NetValue.Strong1 : NetValue.Strong0;
                context.Schedule(2, 0);
            }
            _clockWasHigh = clockIsHigh;
        }

        public void OnScheduledEvent(IChipContext context, int eventId) => context.Drive(4, _latched);
    }
}
