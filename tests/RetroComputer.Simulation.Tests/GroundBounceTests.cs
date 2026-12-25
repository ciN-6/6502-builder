using RetroComputer.Modding;
using RetroComputer.Mods.Core;

namespace RetroComputer.Simulation.Tests;

/// <summary>
/// Ground bounce on the engine: eight outputs of one chip going up at once give a false pulse to the edge pins it holds low,
/// unless a capacitor between its supply nets lies within reach.
/// </summary>
public sealed class GroundBounceTests
{
    private const int Low = 9, Vcc = 10, Gnd = 11;

    /// <summary>Eight outputs Q0 to Q7, one more, S, and the supply.</summary>
    private static readonly PartData Port = new(
        "test.port", "test.part.port",
        [
            .. Enumerable.Range(1, 9).Select(pin => new PinData(pin, pin == 9 ? "S" : $"Q{pin - 1}", PinKind.TriState) { OutputOhms = 50 }),
            new(Vcc, "VCC", PinKind.Power), new(Gnd, "GND", PinKind.Ground),
        ],
        new ModulePackage(11), new Money(1));

    private static readonly PartData Latch = new(
        "test.latch", "test.part.latch", [new(1, "E", PinKind.Input) { Edge = new EdgeThresholds(0.6, 2.2) }], new ModulePackage(1), new Money(1));

    private static readonly PartData Deaf = new(
        "test.deaf", "test.part.deaf", [new(1, "E", PinKind.Input)], new ModulePackage(1), new Money(1));

    private static readonly PartData Capacitor = new(
        "test.capacitor", "test.part.capacitor", [new(1, "1", PinKind.Passive), new(2, "2", PinKind.Passive)], new TwoLeadPackage(6), new Money(1),
        decoupling: new DecouplingData(1, 2, 2000));

    private static readonly PartData Instrument = new(
        "test.instrument", "test.part.instrument", [new(1, "TIP", PinKind.Passive), new(2, "GND", PinKind.Passive)], new ModulePackage(2), new Money(1),
        probes: [new ProbeData("one", "test.probe.one", 1, 2)]);

    private static readonly PartData Supply = new(
        "test.supply", "test.part.supply", [new(1, "H", PinKind.PushPull), new(2, "L", PinKind.PushPull)], new ModulePackage(2), new Money(1));

    private sealed class Rails : IChip
    {
        public void OnInputsChanged(IChipContext context)
        {
            context.Drive(1, NetValue.Strong1);
            context.Drive(2, NetValue.Strong0);
        }

        public void OnScheduledEvent(IChipContext context, int eventId) { }
    }

    /// <summary>At power-on drives S and its outputs to what it is told first, then at 100 ns to what it is told next.</summary>
    private sealed class Writer(int first, int then, NetValue s = NetValue.Strong0) : IChip
    {
        private bool _started;

        public void OnInputsChanged(IChipContext context)
        {
            if (_started) return;
            _started = true;
            context.Drive(Low, s);
            Write(context, first);
            context.Schedule(100, 1);
        }

        public void OnScheduledEvent(IChipContext context, int eventId) => Write(context, then);

        /// <summary>A bit per output; −1 releases them all.</summary>
        private static void Write(IChipContext context, int value)
        {
            for (var bit = 0; bit < 8; bit++)
                context.Drive(bit + 1, value < 0 ? NetValue.Z : (value >> bit & 1) != 0 ? NetValue.Strong1 : NetValue.Strong0);
        }
    }

    private sealed class Struck : IChip
    {
        public List<(int Pin, long Time)> Pulses { get; } = [];

        public void OnInputsChanged(IChipContext context) { }

        public void OnScheduledEvent(IChipContext context, int eventId) { }

        public void OnFalsePulse(IChipContext context, int pin) => Pulses.Add((pin, context.Now));
    }

    private sealed class Listener : IChip
    {
        public List<SignalEdge> Heard { get; } = [];

        public void OnInputsChanged(IChipContext context) { }

        public void OnScheduledEvent(IChipContext context, int eventId) { }

        public void OnSignal(IChipContext context, int probe, in SignalEdge edge) => Heard.Add(edge);
    }

    private static CircuitPoint Pin(int part, int pin) => CircuitPoint.AtPin(part, pin);

    /// <summary>
    /// The writer (part 2) with its VCC and GND at (0, 0) and (0, 100), its S wired to the latch (part 3), and the capacitors
    /// given, each between the two nets named, at the distance given from the writer's GND.
    /// </summary>
    private static (Circuit Circuit, Struck Latched, Listener Probe) Built(
        IChip writer, PartData? latch = null, params (int Mils, CircuitPoint First, CircuitPoint Second)[] capacitors)
    {
        var struck = new Struck();
        var listener = new Listener();
        var port = new CircuitPart(2, Port, writer) { PinPlaces = [.. Enumerable.Repeat(new WorkbenchPoint(0, 100), 9), new(0, 0), new(0, 100)] };
        List<CircuitPart> parts =
        [
            new(1, Supply, new Rails()), port, new(3, latch ?? Latch, struck),
            new(4, Instrument, listener, [new PlantedPin(1, 5, "a1"), new PlantedPin(2, 5, "a30")]),
            new(5, Breadboard.Data, null),
        ];
        List<CircuitWire> wires =
        [
            new(1, Pin(1, 1), Pin(2, Vcc)), new(2, Pin(1, 2), Pin(2, Gnd)), new(3, Pin(2, Low), Pin(3, 1)),
            new(4, Pin(2, Low), CircuitPoint.AtHole(5, "b1")), new(5, Pin(1, 2), CircuitPoint.AtHole(5, "b30")),
        ];
        var id = 10;
        foreach (var (mils, first, second) in capacitors)
        {
            parts.Add(new CircuitPart(id, Capacitor, null) { PinPlaces = [new(0, 100 + mils), new(0, 100 + mils + 100)] });
            wires.Add(new CircuitWire(id, first, Pin(id, 1)));
            wires.Add(new CircuitWire(id + 100, second, Pin(id, 2)));
            id++;
        }
        return (new Circuit(parts, wires), struck, listener);
    }

    private static readonly CircuitPoint Plus = Pin(1, 1), Minus = Pin(1, 2);

    private static SimulationEngine Run((Circuit Circuit, Struck, Listener) built)
    {
        var engine = new SimulationEngine(1);
        engine.Load(built.Circuit);
        engine.Advance(200);
        return engine;
    }

    [Fact]
    public void Eight_outputs_going_up_at_once_give_a_false_pulse_to_the_edge_pin_held_low()
    {
        var built = Built(new Writer(0x00, 0xFF));

        var engine = Run(built);

        Assert.Equal([(1, 100L)], built.Latched.Pulses);
        Assert.Equal(NetValue.Strong0, engine.Read(Pin(3, 1)));
    }

    [Theory]
    [InlineData(0x00, 0x7F)]   // seven go up
    [InlineData(0x01, 0xFF)]   // seven go up, one stays
    [InlineData(-1, 0xFF)]     // eight from released, not from 0
    [InlineData(0xFF, 0x00)]   // eight go down
    public void Fewer_than_eight_from_0_to_1_do_nothing(int first, int then)
    {
        var built = Built(new Writer(first, then));

        Run(built);

        Assert.Empty(built.Latched.Pulses);
    }

    [Theory]
    [InlineData(NetValue.Strong1)]
    [InlineData(NetValue.Z)]
    public void A_pin_the_chip_does_not_hold_low_takes_nothing(NetValue held)
    {
        var built = Built(new Writer(0x00, 0xFF, held));

        Run(built);

        Assert.Empty(built.Latched.Pulses);
    }

    [Fact]
    public void A_pin_that_declares_no_thresholds_takes_nothing()
    {
        var built = Built(new Writer(0x00, 0xFF), Deaf);

        Run(built);

        Assert.Empty(built.Latched.Pulses);
    }

    [Theory]
    [InlineData(2000, 0)]
    [InlineData(2001, 1)]
    public void A_capacitor_between_plus_and_minus_protects_the_chip_within_its_reach(int mils, int pulses)
    {
        var built = Built(new Writer(0x00, 0xFF), capacitors: (mils, Plus, Minus));

        Run(built);

        Assert.Equal(pulses, built.Latched.Pulses.Count);
    }

    [Fact]
    public void A_capacitor_protects_either_way_round_and_the_nearest_one_counts()
    {
        var built = Built(new Writer(0x00, 0xFF), capacitors: [(5000, Plus, Minus), (100, Minus, Plus)]);

        Run(built);

        Assert.Empty(built.Latched.Pulses);
    }

    [Fact]
    public void A_capacitor_that_is_not_between_the_chip_s_supply_nets_does_nothing()
    {
        var built = Built(new Writer(0x00, 0xFF), capacitors: [(0, Plus, Pin(2, Low)), (0, Plus, Plus), (0, Minus, Minus)]);

        Run(built);

        Assert.Single(built.Latched.Pulses);
    }

    /// <summary>The edges the probe on S is told after the eight go up: the bounce is two, up and back 10 ns later.</summary>
    private static List<(long Time, double From, double To)> Spike(int first, int then, params (int, CircuitPoint, CircuitPoint)[] capacitors)
    {
        var built = Built(new Writer(first, then), capacitors: capacitors);
        Run(built);
        return [.. built.Probe.Heard.Where(edge => edge.FromVolts != edge.ToVolts).Select(edge => (edge.Time, edge.FromVolts, edge.ToVolts))];
    }

    [Fact]
    public void A_probe_on_an_output_held_low_is_told_the_spike_smaller_with_a_capacitor()
    {
        Assert.Equal([(100, 0.0, 1.9), (110, 1.9, 0.0)], Spike(0x00, 0xFF));
        Assert.Equal([(100, 0.0, 0.36), (110, 0.36, 0.0)], Spike(0x00, 0xFF, (0, Plus, Minus)));
        Assert.Empty(Spike(0x00, 0x7F));
    }

    /// <summary>Each false pulse it takes raises its eight outputs again, having lowered them: a loop the engine has to end.</summary>
    private sealed class Echo : IChip
    {
        public int Pulses { get; private set; }

        public void OnInputsChanged(IChipContext context)
        {
            if (context.Now != 0 || Pulses > 0) return;
            context.Drive(Low, NetValue.Strong0);
            for (var pin = 1; pin <= 8; pin++)
                context.Drive(pin, NetValue.Strong0);
            context.Schedule(100, 1);
        }

        public void OnScheduledEvent(IChipContext context, int eventId)
        {
            for (var pin = 1; pin <= 8; pin++)
                context.Drive(pin, NetValue.Strong1);
        }

        public void OnFalsePulse(IChipContext context, int pin)
        {
            Pulses++;
            for (var output = 1; output <= 8; output++)
                context.Drive(output, NetValue.Strong0);
            for (var output = 1; output <= 8; output++)
                context.Drive(output, NetValue.Strong1);
        }
    }

    [Fact]
    public void Strikes_that_make_more_strikes_end_after_eight_passes()
    {
        var echo = new Echo();
        var data = new PartData(
            "test.echo", "test.part.echo",
            [.. Port.Pins.Select(pin => pin.Number == 10 ? new PinData(10, "E", PinKind.Input) { Edge = new EdgeThresholds(1, 4) } : pin)],
            new ModulePackage(11), new Money(1));
        var engine = new SimulationEngine(1);
        engine.Load(new Circuit(
            [new(1, Supply, new Rails()), new(2, data, echo)],
            [new(2, Pin(1, 2), Pin(2, Gnd)), new(3, Pin(2, Low), Pin(2, 10))]));

        engine.Advance(200);

        Assert.Equal(8, echo.Pulses);
    }
}
