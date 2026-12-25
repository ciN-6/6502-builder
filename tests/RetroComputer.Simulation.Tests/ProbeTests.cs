using RetroComputer.Modding;
using RetroComputer.Mods.Core;

namespace RetroComputer.Simulation.Tests;

/// <summary>Probes on the engine: what an instrument hears of the voltage at their tips, and the shape of the edges that get there.</summary>
public sealed class ProbeTests
{
    private static readonly PartData Instrument = new(
        "test.instrument", "test.part.instrument", [new(1, "TIP", PinKind.Passive), new(2, "GND", PinKind.Passive)], new ModulePackage(2), new Money(1),
        probes: [new ProbeData("one", "test.probe.one", 1, 2)]);

    private static readonly PartData Source = new(
        "test.source", "test.part.source",
        [new(1, "OUT", PinKind.PushPull) { OutputOhms = 70, EdgeNanoseconds = 3 }, new(2, "Y", PinKind.PushPull), new(3, "GND", PinKind.PushPull)],
        new ModulePackage(3), new Money(1));

    /// <summary>Drives OUT and Y low, and GND low; a test raises them by scheduling.</summary>
    private sealed class Driver : IChip
    {
        public void OnInputsChanged(IChipContext context)
        {
            if (context.Now != 0) return;
            context.Drive(3, NetValue.Strong0);
            context.Drive(1, NetValue.Strong0);
            context.Drive(2, NetValue.Strong0);
            context.Schedule(100, 1);
        }

        public void OnScheduledEvent(IChipContext context, int eventId)
        {
            context.Drive(1, NetValue.Strong1);
            context.Drive(2, NetValue.Strong1);
        }
    }

    private sealed class Listener : IChip
    {
        public List<(SignalEdge Edge, double Span, bool Grounded)> Heard { get; } = [];

        public void OnInputsChanged(IChipContext context) { }

        public void OnScheduledEvent(IChipContext context, int eventId) { }

        public void OnSignal(IChipContext context, int probe, in SignalEdge edge) =>
            Heard.Add((edge, context.ProbeSpanMils(probe), context.ProbeIsGrounded(probe)));
    }

    /// <summary>
    /// A breadboard, the source wired from OUT to column 1 and from Y to column 20, its GND to column 30; the instrument's
    /// tip in a hole of <paramref name="tip"/>'s column and its ground in <paramref name="ground"/>.
    /// </summary>
    private static (Circuit Circuit, Listener Chip) Probed(string? tip, string? ground, params CircuitWire[] more)
    {
        var board = new CircuitPart(1, Breadboard.Data, null);
        var source = new CircuitPart(2, Source, new Driver());
        var chip = new Listener();
        List<PlantedPin> planted = [];
        if (tip is not null) planted.Add(new PlantedPin(1, 1, tip));
        if (ground is not null) planted.Add(new PlantedPin(2, 1, ground));
        var instrument = new CircuitPart(3, Instrument, chip, planted) { PinPlaces = [new(0, 0), new(600, 800)] };
        CircuitWire[] wires =
        [
            new(10, CircuitPoint.AtPin(2, 1), CircuitPoint.AtHole(1, "a1")) { LengthMils = 4000 },
            new(11, CircuitPoint.AtPin(2, 2), CircuitPoint.AtHole(1, "a20")) { LengthMils = 700 },
            new(12, CircuitPoint.AtPin(2, 3), CircuitPoint.AtHole(1, "a30")) { LengthMils = 100 },
            .. more,
        ];
        return (new Circuit([board, source, instrument], wires), chip);
    }

    private static List<(SignalEdge Edge, double Span, bool Grounded)> Heard(Circuit circuit, Listener chip)
    {
        var engine = new SimulationEngine(1);
        engine.Load(circuit);
        engine.Advance(200);
        return chip.Heard;
    }

    [Fact]
    public void A_probe_is_told_each_edge_with_the_shape_the_driver_and_the_wires_on_the_way_give_it()
    {
        // A branch off the way, from column 1 to column 10, adds nothing to it.
        var (circuit, chip) = Probed("b1", "b30", new CircuitWire(13, CircuitPoint.AtHole(1, "c1"), CircuitPoint.AtHole(1, "c10")) { LengthMils = 9000 });

        var heard = Heard(circuit, chip);

        var shape = new EdgeShape(3, 70, 4000);
        Assert.Equal((new SignalEdge(0, 0, 0, shape), 1000.0, true), heard[0]);
        Assert.Equal((new SignalEdge(100, 0, 5, shape), 1000.0, true), heard[1]);
        Assert.Equal(2, heard.Count);
    }

    [Fact]
    public void The_way_to_the_tip_is_the_shortest_one_by_wires_through_the_strips()
    {
        var (circuit, chip) = Probed(
            "b10", "b30",
            new CircuitWire(13, CircuitPoint.AtHole(1, "c1"), CircuitPoint.AtHole(1, "c10")) { LengthMils = 9000 },
            new CircuitWire(14, CircuitPoint.AtHole(1, "d1"), CircuitPoint.AtHole(1, "c5")) { LengthMils = 1000 },
            new CircuitWire(15, CircuitPoint.AtHole(1, "d5"), CircuitPoint.AtHole(1, "d10")) { LengthMils = 1500 });

        Assert.Equal(4000 + 1000 + 1500, Heard(circuit, chip)[^1].Edge.Shape.PathMils);
    }

    [Fact]
    public void An_output_that_says_nothing_of_its_edges_draws_as_8_ns_with_no_wire()
    {
        var (circuit, chip) = Probed("b20", "b30");

        Assert.Equal(new EdgeShape(8, 0, 0), Heard(circuit, chip)[^1].Edge.Shape);
    }

    [Theory]
    [InlineData(null, "b30", -1, true)]
    [InlineData("b1", null, -1, false)]
    [InlineData("b1", "b20", 1000, false)]
    public void A_probe_with_an_end_nowhere_has_no_span_and_only_a_ground_on_a_net_at_0_grounds_it(string? tip, string? ground, double span, bool grounded)
    {
        var (circuit, chip) = Probed(tip, ground);

        var last = Heard(circuit, chip)[^1];

        Assert.Equal((span, grounded), (last.Span, last.Grounded));
    }

    [Fact]
    public void Probing_changes_nothing_of_what_the_nets_are_worth()
    {
        var (with, _) = Probed("b1", "b30");
        var (without, _) = Probed(null, null);
        var (first, second) = (new SimulationEngine(1), new SimulationEngine(1));
        first.Load(with);
        second.Load(without);
        first.Advance(200);
        second.Advance(200);

        foreach (var hole in (string[])["a1", "a20", "a30"])
            Assert.Equal(second.Read(CircuitPoint.AtHole(1, hole)), first.Read(CircuitPoint.AtHole(1, hole)));
    }
}
