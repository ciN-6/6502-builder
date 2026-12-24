using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Allocation.Tests;

/// <summary>A clock ringing through a long wire, a false pulse at each rise: the engine allocates nothing.</summary>
public sealed class RingingAllocationTests
{
    private static readonly PartData Source = new(
        "test.source", "test.part.source", [new(1, "OUT", PinKind.PushPull) { OutputOhms = 70, EdgeNanoseconds = 3 }],
        new ModulePackage(1), new Money(1));

    private static readonly PartData Latch = new(
        "test.latch", "test.part.latch", [new(1, "CK", PinKind.Input) { Edge = new EdgeThresholds(0.4, 4.6) }], new ModulePackage(1), new Money(1));

    [Fact]
    public void Ringing_does_not_allocate()
    {
        var struck = new Struck();
        var engine = new SimulationEngine(seed: 5);
        engine.Load(new Circuit(
            [new CircuitPart(1, Source, new Square()), new CircuitPart(2, Latch, struck)],
            [new CircuitWire(10, CircuitPoint.AtPin(1, 1), CircuitPoint.AtPin(2, 1)) { LengthMils = 20_000 }]));
        engine.Advance(100_000);
        var pulses = struck.Pulses;

        var before = GC.GetAllocatedBytesForCurrentThread();
        engine.Advance(100_000);
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.False(engine.IsStopped);
        Assert.Equal(100, struck.Pulses - pulses);
        Assert.Equal(0, after - before);
    }

    private sealed class Square : IChip
    {
        private bool _high;

        public void OnPowerOn(IChipContext context) => context.Schedule(500, 0);

        public void OnInputsChanged(IChipContext context) => context.Drive(1, _high ? NetValue.Strong1 : NetValue.Strong0);

        public void OnScheduledEvent(IChipContext context, int eventId)
        {
            _high = !_high;
            context.Drive(1, _high ? NetValue.Strong1 : NetValue.Strong0);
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
}
