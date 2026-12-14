using RetroComputer.Modding;
using RetroComputer.Modding.Testing;

namespace RetroComputer.Allocation.Tests;

public sealed class PartTestBenchAllocationTests
{
    private static readonly PartData ClockData = new(
        "test.clock", "test.part.clock",
        [new(1, "OUT", PinKind.PushPull)],
        new ModulePackage(1), new Money(1));

    private static readonly PartData InverterData = new(
        "test.inverter", "test.part.inverter",
        [new(1, "A", PinKind.Input), new(2, "Y", PinKind.PushPull)],
        new ModulePackage(2), new Money(1));

    private static readonly PartData FlipFlopData = new(
        "test.flip-flop", "test.part.flip-flop",
        [new(1, "D", PinKind.Input), new(2, "CLK", PinKind.Input), new(3, "Q", PinKind.PushPull)],
        new ModulePackage(3), new Money(1));

    /// <summary>
    /// The bench's loop and the context it hands parts allocate nothing: a clock, an inverter and a
    /// flip-flop wired as a divider by two run for a while with the allocation counter unchanged.
    /// </summary>
    [Fact]
    public void The_bench_loop_does_not_allocate()
    {
        var bench = new PartTestBench(seed: 5);
        var clk = bench.AddNet();
        var q = bench.AddNet();
        var notQ = bench.AddNet();
        var clock = bench.Place(ClockData, new Clock());
        var inverter = bench.Place(InverterData, new Inverter());
        var flipFlop = bench.Place(FlipFlopData, new FlipFlop());
        bench.Connect(clock, "OUT", clk);
        bench.Connect(flipFlop, "CLK", clk);
        bench.Connect(flipFlop, "Q", q);
        bench.Connect(inverter, "A", q);
        bench.Connect(inverter, "Y", notQ);
        bench.Connect(flipFlop, "D", notQ);
        bench.Drive(q, NetValue.Weak0);
        bench.Advance(10_000);

        var before = GC.GetAllocatedBytesForCurrentThread();
        bench.Advance(1_000_000);
        bench.Drive(q, NetValue.Weak1);
        _ = bench.Read(q);
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0, after - before);
    }

    private sealed class Clock : IChip
    {
        private bool _started;
        private bool _high;

        public void OnInputsChanged(IChipContext context)
        {
            if (_started) return;
            _started = true;
            context.Schedule(5, 0);
        }

        public void OnScheduledEvent(IChipContext context, int eventId)
        {
            _high = !_high;
            context.Drive(1, _high ? NetValue.Strong1 : NetValue.Strong0);
            context.Schedule(5 + context.Random.NextInt32(3), 0);
        }
    }

    private sealed class Inverter : IChip
    {
        public void OnInputsChanged(IChipContext context)
        {
            var a = context.Read(1);
            context.Drive(2, a.IsHigh() ? NetValue.Strong0 : a.IsLow() ? NetValue.Strong1 : NetValue.X);
        }

        public void OnScheduledEvent(IChipContext context, int eventId) { }
    }

    private sealed class FlipFlop : IChip
    {
        private bool _clockWasHigh;
        private NetValue _latched;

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

        public void OnScheduledEvent(IChipContext context, int eventId) => context.Drive(3, _latched);
    }
}
