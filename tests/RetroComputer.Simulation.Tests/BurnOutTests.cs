using RetroComputer.Modding;
using RetroComputer.Modding.Testing;
using RetroComputer.Mods.Core;
using static RetroComputer.Simulation.CircuitPoint;

namespace RetroComputer.Simulation.Tests;

/// <summary>Elements that burn out from too much current, with the parts of <c>core</c>: when, and what is left after.</summary>
public sealed class BurnOutTests
{
    private const int Supply = 1, Source = 2, Part = 3, Series = 4;
    private const long Millisecond = 1_000_000, Second = 1_000 * Millisecond;

    /// <summary>An output behind the 50 Ω of a 65C22's.</summary>
    private static readonly PartData OutputData = new(
        "test.output", "test.part.output", [new(1, "OUT", PinKind.PushPull) { OutputOhms = 50 }], new ModulePackage(1), new Money(1));

    /// <summary>A pin whose chip pulls it to 0 V through 10 Ω, and stands 100 mA there.</summary>
    private static readonly PartData SinkData = new(
        "test.sink", "test.part.sink", [new(1, "IN", PinKind.Analog)], new ModulePackage(1), new Money(1),
        analogElements: [new SourceElementData(1, 0, 0) { MaxAmperes = 0.1 }]);

    [Fact]
    public void An_LED_on_an_output_of_the_65C22_burns_out_after_one_second_and_a_half()
    {
        var engine = Run([new(Source, OutputData, new Tie(NetValue.Strong1)), Led()], (Source, 1, Part, 1), (Part, 2, Supply, 2));

        Assert.Equal(0.050, engine.Current(Part, Mods.Core.Led.Element), 1e-6);
        AssertBurnsAt(engine, 1.5);
    }

    [Fact]
    public void An_LED_between_the_rails_burns_out_after_a_ninth_of_a_second_and_goes_dark()
    {
        var engine = Run([Led()], (Supply, 1, Part, 1), (Part, 2, Supply, 2));
        Assert.Equal((0.300, 1), (Math.Round(engine.Current(Part, 0), 6), engine.Visual(Part, 0)));

        AssertBurnsAt(engine, 1 / 9.0);

        Assert.Equal((0, 0), (engine.Current(Part, 0), engine.Visual(Part, 0)));
    }

    [Fact]
    public void A_15_ohm_resistor_between_the_rails_burns_out_after_two_thirds_of_a_second_or_so()
    {
        var engine = Run([Resistor(Part, Resistor15.Data)], (Supply, 1, Part, 1), (Part, 2, Supply, 2));

        // 333 mA for the 129 mA a quarter of a watt allows.
        AssertBurnsAt(engine, 1 / (5 / 15.0 / Math.Sqrt(0.25 / 15) - 1));
    }

    [Fact]
    public void An_LED_through_220_ohms_and_a_220_or_1k_resistor_between_the_rails_never_burn_out()
    {
        var engine = Run(
            [Led(), Resistor(Series, Resistor220.Data), Resistor(5, Resistor220.Data), Resistor(6, Mods.Core.Resistor.Data)],
            (Supply, 1, Part, 1), (Part, 2, Series, 1), (Series, 2, Supply, 2),
            (Supply, 1, 5, 1), (5, 2, Supply, 2), (Supply, 1, 6, 1), (6, 2, Supply, 2));

        engine.Advance(3600 * Second);

        Assert.Empty(engine.Reports.ToArray());
        Assert.All(new[] { Part, Series, 5, 6 }, id => Assert.Equal((0, false), (engine.Overload(id, 0), engine.IsBurnt(id, 0))));
    }

    [Fact]
    public void An_LED_that_blinks_burns_out_after_the_same_time_lit()
    {
        // Lit 110 ms, dark 110 ms: 70 ms into the fourteenth time it is lit it reaches 1.5 s, 2.93 s after the start.
        var engine = Run([new(Source, OutputData, new Blinker(110 * Millisecond)), Led()], (Source, 1, Part, 1), (Part, 2, Supply, 2));
        engine.Advance(150 * Millisecond);
        var dark = engine.Overload(Part, 0);
        Assert.Equal(0.11 / 1.5, dark, 1e-6);

        engine.Advance(40 * Millisecond);
        Assert.Equal(dark, engine.Overload(Part, 0));

        AssertBurnsAt(engine, 2.93);
    }

    [Fact]
    public void The_same_circuit_burns_at_the_same_nanosecond_however_time_is_cut()
    {
        static (long, ulong) Burn(long step)
        {
            var engine = Run([new(Source, OutputData, new Blinker(7_777_777)), Led()], (Source, 1, Part, 1), (Part, 2, Supply, 2));
            while (engine.Now < 4 * Second)
                engine.Advance(step);
            return (Assert.Single(engine.Reports.ToArray()).Time, engine.StateFingerprint());
        }

        var once = Burn(4 * Second);

        Assert.Equal(once, Burn(4 * Second));
        Assert.Equal(once, Burn(4 * Millisecond));
    }

    [Fact]
    public void The_overload_survives_a_recompilation_while_the_part_stays_in_place_with_a_chip_or_without()
    {
        var led = Led();
        CircuitPart[] parts = [new(Supply, TestParts.SupplyData, new Supply()), led, Resistor(Series, Resistor15.Data)];
        CircuitWire[] wires = [Wire(1, Supply, 1, Part, 1), Wire(2, Part, 2, Supply, 2), Wire(3, Supply, 1, Series, 1), Wire(4, Series, 2, Supply, 2)];
        var engine = new SimulationEngine(seed: 1);
        engine.Load(new Circuit(parts, wires));
        engine.Advance(50 * Millisecond);
        var (ledBefore, resistorBefore) = (engine.Overload(Part, 0), engine.Overload(Series, 0));
        Assert.True(ledBefore > 0.4 && resistorBefore > 0.05);

        // Taken off the supply, neither goes down; put back, both go on from there.
        engine.Load(new Circuit(parts, []));
        engine.Advance(Second);
        Assert.Equal((ledBefore, resistorBefore), (engine.Overload(Part, 0), engine.Overload(Series, 0)));
        engine.Load(new Circuit(parts, wires));
        engine.Advance(Second);

        var reports = engine.Reports.ToArray();
        Assert.Equal([(Part, SimulationReportKind.BurnOut), (Series, SimulationReportKind.BurnOut)], reports.Select(report => (report.PartId, report.Kind)));
        Assert.Equal(1 + 1 / 9.0, reports[0].Time / 1e9, 1e-6);

        // A new LED in its place starts afresh.
        engine.Load(new Circuit([parts[0], Led(), parts[2]], wires));
        Assert.Equal((0, false), (engine.Overload(Part, 0), engine.IsBurnt(Part, 0)));
    }

    [Fact]
    public void A_part_that_comes_in_burnt_is_open_and_never_burns_again()
    {
        var engine = Run([Led() with { BurntElements = [0] }, Resistor(Series, Resistor15.Data) with { BurntElements = [0] }],
            (Supply, 1, Part, 1), (Part, 2, Supply, 2), (Supply, 1, Series, 1), (Series, 2, Supply, 2));

        engine.Advance(10 * Second);

        Assert.Empty(engine.Reports.ToArray());
        Assert.Equal((true, 0, 0), (engine.IsBurnt(Part, 0), engine.Current(Part, 0), engine.Overload(Part, 0)));
    }

    /// <summary>The value of a net beside a burnt part does not depend on when it burnt: nets read the same after a recompilation.</summary>
    [Fact]
    public void Burnt_a_resistor_joins_its_nets_no_more_and_a_recompilation_changes_nothing()
    {
        var probe = new CircuitPart(5, TestParts.ProbeData, null);
        CircuitPart[] parts = [new(Supply, TestParts.SupplyData, new Supply()), Led(), Resistor(Series, Resistor15.Data), Resistor(6, Mods.Core.Resistor.Data), probe];

        // The 15 Ω burns between the rail and the LED's anode, which a 1 kΩ then holds alone.
        CircuitWire[] wires = [Wire(1, Supply, 1, Series, 1), Wire(2, Series, 2, Part, 1), Wire(3, Part, 2, Supply, 2), Wire(4, Series, 2, 5, 1), Wire(5, Supply, 1, 6, 1), Wire(6, 6, 2, Part, 1)];
        var engine = new SimulationEngine(seed: 1);
        engine.Load(new Circuit([.. parts.Select(part => part.Id == Part ? part with { Data = Unlimited(Mods.Core.Led.Data) } : part)], wires));
        Assert.True(engine.Current(Part, 0) > 0.1);

        // 3 V over 25 Ω, 120 mA, is under the 129 of the 15 Ω: the same resistor for an eighth of a watt burns.
        engine.Advance(Second);
        Assert.Empty(engine.Reports.ToArray());
        parts[2] = Resistor(Series, With15Ohms(maxWatts: 0.125));
        parts[1] = parts[1] with { Data = Unlimited(Mods.Core.Led.Data) };
        engine.Load(new Circuit(parts, wires));
        engine.Advance(10 * Second);

        Assert.Equal(Series, Assert.Single(engine.Reports.ToArray()).PartId);
        Assert.Equal(3 / 1010.0, engine.Current(Part, 0), 1e-6);
        var (volts, value) = (engine.Voltage(AtPin(5, 1)), engine.Read(AtPin(5, 1)));

        parts[2] = parts[2] with { BurntElements = [0] };
        engine.Load(new Circuit(parts, wires));
        Assert.Equal((volts, value), (engine.Voltage(AtPin(5, 1)), engine.Read(AtPin(5, 1))));
    }

    [Fact]
    public void A_resistor_between_two_logic_nets_brings_no_level_once_burnt()
    {
        var engine = Run([Resistor(Part, With15Ohms(maxWatts: 0.25)), new(Source, TestParts.ProbeData, null), Resistor(Series, Mods.Core.Resistor.Data)],
            (Supply, 1, Part, 1), (Part, 2, Source, 1));
        Assert.Equal(NetValue.Weak1, engine.Read(AtPin(Source, 1)));

        // Grounded, it burns; the net it held then only has the ground.
        engine.Load(new Circuit(
            [new(Supply, TestParts.SupplyData, new Supply()), Resistor(Part, Resistor15.Data), new(Source, TestParts.ProbeData, null), new(9, TestParts.TieData, new Drop(Second))],
            [Wire(1, Supply, 1, Part, 1), Wire(2, Part, 2, Source, 1), Wire(3, 9, 1, Source, 1)]));
        Assert.Equal(NetValue.Strong0, engine.Read(AtPin(Source, 1)));
        engine.Advance(2 * Second);

        Assert.True(engine.IsBurnt(Part, 0));
        Assert.Equal(NetValue.Z, engine.Read(AtPin(Source, 1)));
    }

    [Fact]
    public void Two_LEDs_side_by_side_burn_at_the_same_instant_and_are_each_reported()
    {
        var engine = Run([Led(), Led(Series)], (Supply, 1, Part, 1), (Part, 2, Supply, 2), (Supply, 1, Series, 1), (Series, 2, Supply, 2));

        engine.Advance(Second);

        var reports = engine.Reports.ToArray();
        Assert.Equal([Part, Series], reports.Select(report => report.PartId));
        Assert.Equal(reports[0].Time, reports[1].Time);
    }

    [Fact]
    public void A_source_element_burns_out_too_and_its_chip_no_longer_drives_through_it()
    {
        var sink = new Sink();
        var engine = Run([new(Part, SinkData, sink)], (Supply, 1, Part, 1));
        Assert.Equal(-0.5, engine.Current(Part, 0), 1e-9);

        AssertBurnsAt(engine, 0.25);

        ((IChipContext)engine.Observe(Part, null)!).SetElement(0, 1, 0);
        engine.Advance(Second);
        Assert.Equal((0, 0), (engine.Current(Part, 0), sink.Amperes));
    }

    /// <summary>What watches the part hears of the current gone, though no net moved.</summary>
    [Fact]
    public void An_observer_is_called_as_the_part_burns()
    {
        var engine = Run([Led()], (Supply, 1, Part, 1), (Part, 2, Supply, 2));
        var observer = new Watcher();
        engine.Observe(Part, observer);

        engine.Advance(Second);

        var (time, amperes) = Assert.Single(observer.Seen);
        Assert.Equal((engine.Reports[0].Time, 0), (time, amperes));
    }

    [Theory]
    [InlineData(1000, 0)]
    [InlineData(15, 0)]
    [InlineData(0, 40_000_000)]
    public void The_part_test_bench_burns_parts_at_the_same_nanosecond(double seriesOhms, long halfPeriod)
    {
        var clock = halfPeriod > 0 ? (Func<IChip>)(() => new Blinker(halfPeriod)) : () => new Tie(NetValue.Strong1);
        var series = seriesOhms > 0 ? With15Ohms(0.25, seriesOhms) : With15Ohms(0.25, 1e-3);
        var engine = Run([new(Source, OutputData, clock()), Led(), Resistor(Series, Unlimited(series))], (Source, 1, Series, 1), (Series, 2, Part, 1), (Part, 2, Supply, 2));

        var bench = new PartTestBench(seed: 1);
        var (output, anode, ground) = (bench.AddNet(), bench.AddNet(), bench.AddNet());
        bench.Drive(ground, NetValue.Strong0);
        var (led, resistor) = (bench.Place(Mods.Core.Led.Data, new LedChip()), bench.Place(Unlimited(series), null));
        bench.Connect(led, 1, anode);
        bench.Connect(led, 2, ground);
        bench.Connect(resistor, 1, output);
        bench.Connect(resistor, 2, anode);
        bench.Connect(bench.Place(OutputData, clock()), 1, output);

        for (var i = 0; i < 100; i++)
        {
            engine.Advance(77 * Millisecond);
            bench.Advance(77 * Millisecond);
            Assert.Equal(engine.IsBurnt(Part, 0), bench.IsBurnt(led, 0));
            Assert.Equal(engine.Overload(Part, 0), bench.Overload(led, 0), 1e-9);
            Assert.Equal(engine.Visual(Part, 0), bench.Visual(led, "brightness"), 1e-9);
        }
        Assert.Equal(seriesOhms < 1000, bench.IsBurnt(led, 0));
    }

    /// <summary>The one element that burns does so at this many seconds, to 1 %, and not a nanosecond before it is told.</summary>
    private static void AssertBurnsAt(SimulationEngine engine, double seconds)
    {
        while (engine.Reports.IsEmpty && engine.Now < 100 * Second)
            engine.Advance(10 * Millisecond);

        var report = Assert.Single(engine.Reports.ToArray());
        Assert.Equal((SimulationReportKind.BurnOut, Part, 0), (report.Kind, report.PartId, report.Element));
        Assert.InRange(report.Time / 1e9, seconds * 0.99, seconds * 1.01);
        Assert.Equal((true, 0), (engine.IsBurnt(Part, 0), engine.Overload(Part, 0)));
        engine.Advance(10 * Second);
        Assert.Single(engine.Reports.ToArray());
        engine.ClearReports();
    }

    private static CircuitPart Led(int id = Part) => new(id, Mods.Core.Led.Data, new LedChip());

    private static CircuitPart Resistor(int id, PartData data) => new(id, data, null);

    private static PartData With15Ohms(double maxWatts, double ohms = 15) => new(
        "test.resistor", "test.part.resistor", Mods.Core.Resistor.Data.Pins, Mods.Core.Resistor.Data.Package, new Money(1),
        resistors: [new ResistorData(1, 2, ohms) { MaxWatts = maxWatts }]);

    /// <summary>The same part, standing any current.</summary>
    private static PartData Unlimited(PartData data) => new(
        data.Id, data.NameKey, data.Pins, data.Package, data.Price, visualChannels: data.VisualChannels,
        resistors: [.. data.Resistors.Select(resistor => resistor with { MaxWatts = null })],
        analogElements: [.. data.AnalogElements.Select(element => element with { MaxAmperes = null })]);

    private static CircuitWire Wire(int id, int from, int fromPin, int to, int toPin) => new(id, AtPin(from, fromPin), AtPin(to, toPin));

    /// <summary>The parts and a supply (part 1: 5 V on pin 1, 0 V on pin 2), wired pin to pin, just loaded.</summary>
    private static SimulationEngine Run(CircuitPart[] parts, params (int From, int FromPin, int To, int ToPin)[] wires)
    {
        var engine = new SimulationEngine(seed: 1);
        engine.Load(new Circuit(
            [new CircuitPart(Supply, TestParts.SupplyData, new Supply()), .. parts],
            [.. wires.Select((wire, i) => Wire(i + 1, wire.From, wire.FromPin, wire.To, wire.ToPin))]));
        return engine;
    }

    /// <summary>High for a half period, then low for another, from its power-on.</summary>
    private sealed class Blinker(long halfPeriod) : IChip
    {
        public void OnPowerOn(IChipContext context) => context.Schedule(0, 1);

        public void OnInputsChanged(IChipContext context) { }

        public void OnScheduledEvent(IChipContext context, int eventId)
        {
            context.Drive(1, eventId == 1 ? NetValue.Strong1 : NetValue.Strong0);
            context.Schedule(halfPeriod, 1 - eventId);
        }
    }

    /// <summary>Holds its pin at 0, then lets go of it.</summary>
    private sealed class Drop(long after) : IChip
    {
        public void OnPowerOn(IChipContext context)
        {
            context.Drive(1, NetValue.Strong0);
            context.Schedule(after, 0);
        }

        public void OnInputsChanged(IChipContext context) { }

        public void OnScheduledEvent(IChipContext context, int eventId) => context.Drive(1, NetValue.Z);
    }

    private sealed class Sink : IChip
    {
        public double Amperes { get; private set; }

        public void OnPowerOn(IChipContext context) => context.SetElement(0, 0.1, 0);

        public void OnInputsChanged(IChipContext context) => Amperes = context.Current(0);

        public void OnScheduledEvent(IChipContext context, int eventId) { }
    }

    private sealed class Watcher : IPartObserver
    {
        public List<(long Time, double Amperes)> Seen { get; } = [];

        public void Observe(IObservedPart part) => Seen.Add((part.Now, part.Current(0)));
    }
}
