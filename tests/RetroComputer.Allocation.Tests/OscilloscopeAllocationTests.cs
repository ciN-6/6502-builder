using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Simulation;

namespace RetroComputer.Allocation.Tests;

/// <summary>An oscilloscope capturing on the engine, a probe on a square wave, allocates nothing.</summary>
public sealed class OscilloscopeAllocationTests
{
    private static readonly PartData SourceData = new(
        "test.source", "test.part.source",
        [new(1, "OUT", PinKind.PushPull) { OutputOhms = 70, EdgeNanoseconds = 3 }, new(2, "GND", PinKind.PushPull)],
        new ModulePackage(2), new Money(1));

    /// <summary>500 ns a division, its columns drawn from the edges kept, and 1 ms, its columns marked edge by edge.</summary>
    [Theory]
    [InlineData(8)]
    [InlineData(18)]
    public void Capturing_does_not_allocate(int timeBase)
    {
        const int board = 1, source = 2, oscilloscopeId = 3;
        var oscilloscope = new Counted();
        var engine = new SimulationEngine(seed: 5);
        engine.Load(new Circuit(
            [
                new CircuitPart(board, Breadboard.Data, null),
                new CircuitPart(source, SourceData, new Square()),
                new CircuitPart(oscilloscopeId, Oscilloscope.Data, oscilloscope,
                    [new PlantedPin(Oscilloscope.Tip1, board, "b1"), new PlantedPin(Oscilloscope.Ground1, board, "b30")])
                {
                    PinPlaces = [new(100, 0), new(3000, 0), new(0, 0), new(0, 0)],
                },
            ],
            [
                new CircuitWire(10, CircuitPoint.AtPin(source, 1), CircuitPoint.AtHole(board, "a1")) { LengthMils = 4000 },
                new CircuitWire(11, CircuitPoint.AtPin(source, 2), CircuitPoint.AtHole(board, "a30")) { LengthMils = 100 },
            ]));
        engine.SetControl(oscilloscopeId, Oscilloscope.TimeBase, timeBase);
        engine.Advance(200_000_000);
        var captured = oscilloscope.Captures;

        var before = GC.GetAllocatedBytesForCurrentThread();
        engine.Advance(200_000_000);
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.False(engine.IsStopped);
        Assert.True(oscilloscope.Captures > captured + 5, $"{oscilloscope.Captures - captured} captures");
        Assert.Equal(0, after - before);
    }

    private sealed class Square : IChip
    {
        private bool _high;

        public void OnPowerOn(IChipContext context) => context.Schedule(500, 0);

        public void OnInputsChanged(IChipContext context)
        {
            context.Drive(2, NetValue.Strong0);
            context.Drive(1, _high ? NetValue.Strong1 : NetValue.Strong0);
        }

        public void OnScheduledEvent(IChipContext context, int eventId)
        {
            _high = !_high;
            context.Drive(1, _high ? NetValue.Strong1 : NetValue.Strong0);
            context.Schedule(500, 0);
        }
    }

    /// <summary>The oscilloscope, its captures counted from its reading.</summary>
    private sealed class Counted : IChip
    {
        private readonly Oscilloscope _oscilloscope = new();

        public double Captures { get; private set; }

        public void OnPowerOn(IChipContext context) => _oscilloscope.OnPowerOn(context);

        public void OnInputsChanged(IChipContext context) => _oscilloscope.OnInputsChanged(context);

        public void OnControlChanged(IChipContext context, int control) => _oscilloscope.OnControlChanged(context, control);

        public void OnSignal(IChipContext context, int probe, in SignalEdge edge) => _oscilloscope.OnSignal(context, probe, edge);

        public void OnScheduledEvent(IChipContext context, int eventId)
        {
            _oscilloscope.OnScheduledEvent(context, eventId);
            Captures = context.Reading[0];
        }
    }
}
