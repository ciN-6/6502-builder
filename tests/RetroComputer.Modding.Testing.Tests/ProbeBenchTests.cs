namespace RetroComputer.Modding.Testing.Tests;

/// <summary>An instrument's probe on the part test bench: what its chip reads and hears (contract 0.34.0).</summary>
public sealed class ProbeBenchTests
{
    private static readonly PartData Instrument = new(
        "test.instrument", "test.part.instrument", [new(1, "TIP", PinKind.Passive), new(2, "GND", PinKind.Passive)], new ModulePackage(2), new Money(1),
        probes: [new ProbeData("one", "test.probe.one", 1, 2)]);

    private static readonly EdgeShape Shape = new(3, 70, 1000);

    private sealed class Listener : IChip
    {
        public List<(int Probe, SignalEdge Edge, double Span, bool Grounded)> Heard { get; } = [];

        public void OnInputsChanged(IChipContext context) { }

        public void OnScheduledEvent(IChipContext context, int eventId) { }

        public void OnSignal(IChipContext context, int probe, in SignalEdge edge) =>
            Heard.Add((probe, edge, context.ProbeSpanMils(probe), context.ProbeIsGrounded(probe)));
    }

    private static (PartTestBench Bench, BenchPart Part, Listener Chip, BenchNet Tip, BenchNet Ground) Placed()
    {
        var bench = new PartTestBench(1);
        var chip = new Listener();
        var part = bench.Place(Instrument, chip);
        var (tip, ground) = (bench.AddNet(), bench.AddNet());
        bench.Connect(part, 1, tip);
        bench.Connect(part, 2, ground);
        return (bench, part, chip, tip, ground);
    }

    [Fact]
    public void A_probe_set_is_read_again_then_told_each_change_at_its_tip()
    {
        var (bench, part, chip, tip, ground) = Placed();
        bench.Drive(ground, NetValue.Strong0);
        Assert.Empty(chip.Heard);

        bench.SetProbe(part, "one", 200, Shape);
        bench.Advance(50);
        bench.Drive(tip, NetValue.Strong1);

        Assert.Equal(
            [(0, new SignalEdge(0, 0, 0, Shape), 200.0, true), (0, new SignalEdge(50, 0, 5, Shape), 200.0, true)],
            chip.Heard);
    }

    [Fact]
    public void A_probe_is_grounded_only_while_its_ground_is_held_at_0_and_an_unplaced_one_has_no_span()
    {
        var (bench, part, chip, _, _) = Placed();

        bench.SetProbe(part, "one", -1, Shape);

        var (_, _, span, grounded) = Assert.Single(chip.Heard);
        Assert.Equal((-1.0, false), (span, grounded));
    }

    [Fact]
    public void A_test_can_hand_the_chip_any_edge()
    {
        var (bench, part, chip, _, _) = Placed();
        var edge = new SignalEdge(7, 0, 5, Shape);

        bench.Signal(part, "one", edge);

        Assert.Equal(edge, Assert.Single(chip.Heard).Edge);
    }
}
