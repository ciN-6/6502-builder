using RetroComputer.Modding;

namespace RetroComputer.Simulation.Tests;

/// <summary>
/// Ringing on the engine: a fast edge through a long wire falls back under what an edge pin surely reads as 1, and that pin
/// takes a false pulse at each rise (ADR-0002).
/// </summary>
public sealed class RingingTests
{
    private const int Out = 1, Driver = 1, Receiver = 2, Other = 3;

    /// <summary>24 cm and 25 cm of wire, in thousandths of an inch.</summary>
    private const int Short = 9449, Long = 9843;

    private static PartData Source(double ohms, double riseNanoseconds) => new(
        "test.source", "test.part.source",
        [new(Out, "OUT", PinKind.PushPull) { OutputOhms = ohms, EdgeNanoseconds = riseNanoseconds }],
        new ModulePackage(1), new Money(1));

    private static readonly PartData Oscillator = Source(70, 3);

    private static readonly PartData Latch = new(
        "test.latch", "test.part.latch", [new(1, "CK", PinKind.Input) { Edge = new EdgeThresholds(0.4, 4.6) }], new ModulePackage(1), new Money(1));

    private static readonly PartData Deaf = new(
        "test.deaf", "test.part.deaf", [new(1, "CK", PinKind.Input)], new ModulePackage(1), new Money(1));

    /// <summary>Low at power-on, then changes every 500 ns.</summary>
    private sealed class Square : IChip
    {
        private bool _high;

        public void OnPowerOn(IChipContext context)
        {
            _high = false;
            context.Schedule(500, 0);
        }

        public void OnInputsChanged(IChipContext context) => context.Drive(Out, _high ? NetValue.Strong1 : NetValue.Strong0);

        public void OnScheduledEvent(IChipContext context, int eventId)
        {
            _high = !_high;
            context.Drive(Out, _high ? NetValue.Strong1 : NetValue.Strong0);
            context.Schedule(500, 0);
        }
    }

    private sealed class Counter : IChip
    {
        private bool _high;

        /// <summary>What it heard, in order: the level it read, or a false pulse.</summary>
        public List<(string What, long Time)> Heard { get; } = [];

        public void OnInputsChanged(IChipContext context)
        {
            var high = context.Read(1) == NetValue.Strong1;
            if (high == _high) return;
            _high = high;
            Heard.Add((high ? "up" : "down", context.Now));
        }

        public void OnScheduledEvent(IChipContext context, int eventId) { }

        public void OnFalsePulse(IChipContext context, int pin) => Heard.Add(($"pulse {pin}", context.Now));
    }

    /// <summary>Holds S low, and raises its eight other outputs at once on the false pulse its clock takes.</summary>
    private sealed class Port : IChip
    {
        public void OnInputsChanged(IChipContext context)
        {
            context.Drive(PortS, NetValue.Strong0);
            if (context.Now == 0) Write(context, NetValue.Strong0);
        }

        public void OnScheduledEvent(IChipContext context, int eventId) { }

        public void OnFalsePulse(IChipContext context, int pin) => Write(context, NetValue.Strong1);

        private static void Write(IChipContext context, NetValue value)
        {
            for (var output = 1; output <= GroundBounce.Outputs; output++)
                context.Drive(output, value);
        }
    }

    /// <summary>Reads its D pin when its E pin takes a false pulse.</summary>
    private sealed class Spy : IChip
    {
        public List<NetValue> Read { get; } = [];

        public void OnInputsChanged(IChipContext context) { }

        public void OnScheduledEvent(IChipContext context, int eventId) { }

        public void OnFalsePulse(IChipContext context, int pin) => Read.Add(context.Read(SpyD));
    }

    private const int PortS = 9, PortClock = 10, SpyE = 1, SpyD = 2;

    [Fact]
    public void Outputs_raised_by_a_ringing_pulse_are_settled_before_their_ground_bounce_strikes()
    {
        var port = new PartData(
            "test.port", "test.part.port",
            [
                .. Enumerable.Range(1, PortS).Select(pin => new PinData(pin, $"Q{pin - 1}", PinKind.TriState)),
                new(PortClock, "CK", PinKind.Input) { Edge = new EdgeThresholds(0.4, 4.6) },
            ],
            new ModulePackage(PortClock), new Money(1));
        var spied = new PartData(
            "test.spy", "test.part.spy",
            [new(SpyE, "E", PinKind.Input) { Edge = new EdgeThresholds(0.6, 2.2) }, new(SpyD, "D", PinKind.Input)],
            new ModulePackage(2), new Money(1));
        var spy = new Spy();
        var engine = new SimulationEngine(1);
        engine.Load(new Circuit(
            [new CircuitPart(Driver, Oscillator, new Square()), new CircuitPart(Receiver, port, new Port()), new CircuitPart(Other, spied, spy)],
            [
                new CircuitWire(10, CircuitPoint.AtPin(Driver, Out), CircuitPoint.AtPin(Receiver, PortClock)) { LengthMils = Long },
                new CircuitWire(11, CircuitPoint.AtPin(Receiver, PortS), CircuitPoint.AtPin(Other, SpyE)),
                new CircuitWire(12, CircuitPoint.AtPin(Receiver, 1), CircuitPoint.AtPin(Other, SpyD)),
            ]));

        engine.Advance(600);

        Assert.Equal([NetValue.Strong1], spy.Read);
    }

    private static (List<(string What, long Time)> Heard, ulong Fingerprint) Run(
        int mils, PartData? source = null, PartData? receiver = null, int? branchMils = null)
    {
        var counter = new Counter();
        List<CircuitPart> parts = [new(Driver, source ?? Oscillator, new Square()), new(Receiver, receiver ?? Latch, counter)];
        List<CircuitWire> wires = [new(10, CircuitPoint.AtPin(Driver, Out), CircuitPoint.AtPin(Receiver, 1)) { LengthMils = mils }];
        if (branchMils is { } branch)
        {
            parts.Add(new CircuitPart(Other, Deaf, new Counter()));
            wires.Add(new CircuitWire(11, CircuitPoint.AtPin(Driver, Out), CircuitPoint.AtPin(Other, 1)) { LengthMils = branch });
        }
        var engine = new SimulationEngine(1);
        engine.Load(new Circuit(parts, wires));
        engine.Advance(1600);
        return (counter.Heard, engine.StateFingerprint());
    }

    private static readonly (string, long)[] Clean = [("up", 500), ("down", 1000), ("up", 1500)];

    [Fact]
    public void Through_24_cm_of_wire_nothing_more_than_the_clock_is_heard() => Assert.Equal(Clean, Run(Short).Heard);

    [Fact]
    public void Through_25_cm_every_rise_gives_one_false_pulse_after_it_and_no_fall_does()
    {
        var first = Run(Long);

        Assert.Equal([("up", 500), ("pulse 1", 500), ("down", 1000), ("up", 1500), ("pulse 1", 1500)], first.Heard);
        var second = Run(Long);
        Assert.Equal(first.Heard, second.Heard);
        Assert.Equal(first.Fingerprint, second.Fingerprint);
    }

    /// <summary>The clock module's edges, 100 ns from a perfect output, and a slow edge from a resistive one.</summary>
    [Theory]
    [InlineData(0, 100)]
    [InlineData(70, 100)]
    [InlineData(70, 0)]
    public void A_slow_edge_or_an_undeclared_one_never_rings_even_through_a_metre(double ohms, double riseNanoseconds) =>
        Assert.Equal(Clean, Run(39370, Source(ohms, riseNanoseconds)).Heard);

    /// <summary>A pin that reads 1 from 4 V, as the 65C22's PHI2 does, is reached only past a metre.</summary>
    [Theory]
    [InlineData(39_370, 0)]
    [InlineData(60_000, 2)]
    public void A_pin_with_a_wider_margin_takes_a_pulse_only_from_more_than_a_metre(int mils, int pulses)
    {
        var via = new PartData(
            "test.via", "test.part.via", [new(1, "CK", PinKind.Input) { Edge = new EdgeThresholds(1.0, 4.0) }], new ModulePackage(1), new Money(1));

        Assert.Equal(pulses, Run(mils, receiver: via).Heard.Count(heard => heard.What == "pulse 1"));
    }

    [Fact]
    public void A_pin_that_acts_on_no_edge_takes_nothing() => Assert.Equal(Clean, Run(Long, receiver: Deaf).Heard);

    [Fact]
    public void A_longer_branch_off_the_way_changes_nothing()
    {
        Assert.Equal(Clean, Run(Short, branchMils: 40_000).Heard);
        Assert.Equal(Run(Short, branchMils: 100).Fingerprint, Run(Short, branchMils: 40_000).Fingerprint);
    }
}
