using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Simulation;

namespace RetroComputer.Allocation.Tests;

/// <summary>
/// Eight outputs going up together again and again, an edge pin struck each time and a probe told the spike: the engine
/// allocates nothing.
/// </summary>
public sealed class GroundBounceAllocationTests
{
    private const int Low = 9, Gnd = 10;

    private static readonly PartData Port = new(
        "test.port", "test.part.port",
        [
            .. Enumerable.Range(1, 9).Select(pin => new PinData(pin, $"Q{pin}", PinKind.TriState) { OutputOhms = 50 }),
            new(Gnd, "GND", PinKind.PushPull),
        ],
        new ModulePackage(10), new Money(1));

    private static readonly PartData Latch = new(
        "test.latch", "test.part.latch", [new(1, "E", PinKind.Input) { Edge = new EdgeThresholds(0.6, 2.2) }], new ModulePackage(1), new Money(1));

    private static readonly PartData Instrument = new(
        "test.instrument", "test.part.instrument", [new(1, "TIP", PinKind.Passive), new(2, "GND", PinKind.Passive)], new ModulePackage(2), new Money(1),
        probes: [new ProbeData("one", "test.probe.one", 1, 2)]);

    [Fact]
    public void Ground_bounce_does_not_allocate()
    {
        const int port = 1, latch = 2, instrument = 3, board = 4;
        var struck = new Struck();
        var listener = new Listener();
        var engine = new SimulationEngine(seed: 5);
        engine.Load(new Circuit(
            [
                new CircuitPart(port, Port, new Toggling()),
                new CircuitPart(latch, Latch, struck),
                new CircuitPart(instrument, Instrument, listener, [new PlantedPin(1, board, "a1"), new PlantedPin(2, board, "a30")]),
                new CircuitPart(board, Breadboard.Data, null),
            ],
            [
                new CircuitWire(10, CircuitPoint.AtPin(port, Low), CircuitPoint.AtPin(latch, 1)),
                new CircuitWire(11, CircuitPoint.AtPin(port, Low), CircuitPoint.AtHole(board, "b1")),
                new CircuitWire(12, CircuitPoint.AtPin(port, Gnd), CircuitPoint.AtHole(board, "b30")),
            ]));
        engine.Advance(100_000);
        var (pulses, edges) = (struck.Pulses, listener.Edges);

        var before = GC.GetAllocatedBytesForCurrentThread();
        engine.Advance(100_000);
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.False(engine.IsStopped);
        Assert.True(struck.Pulses > pulses + 50, $"{struck.Pulses - pulses} false pulses");
        Assert.True(listener.Edges > edges + 100, $"{listener.Edges - edges} edges");
        Assert.Equal(0, after - before);
    }

    /// <summary>Holds its ninth output low and takes the eight others from low to high and back every 500 ns.</summary>
    private sealed class Toggling : IChip
    {
        private bool _high;

        public void OnPowerOn(IChipContext context) => context.Schedule(500, 0);

        public void OnInputsChanged(IChipContext context) { }

        public void OnScheduledEvent(IChipContext context, int eventId)
        {
            context.Drive(Low, NetValue.Strong0);
            context.Drive(Gnd, NetValue.Strong0);
            for (var pin = 1; pin < Low; pin++)
                context.Drive(pin, _high ? NetValue.Strong1 : NetValue.Strong0);
            _high = !_high;
            context.Schedule(500, 0);
        }
    }

    private sealed class Struck : IChip
    {
        public int Pulses { get; private set; }

        public void OnInputsChanged(IChipContext context) { }

        public void OnScheduledEvent(IChipContext context, int eventId) { }

        public void OnFalsePulse(IChipContext context, int pin) => Pulses++;
    }

    private sealed class Listener : IChip
    {
        public int Edges { get; private set; }

        public void OnInputsChanged(IChipContext context) { }

        public void OnScheduledEvent(IChipContext context, int eventId) { }

        public void OnSignal(IChipContext context, int probe, in SignalEdge edge) => Edges++;
    }
}
