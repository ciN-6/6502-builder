using RetroComputer.Modding;
using RetroComputer.Mods.Core;

namespace RetroComputer.Allocation.Tests;

public sealed class ClockJudgeAllocationTests
{
    /// <summary>The clock judge over good periods, dips that break, a silence and a ground gone far: nothing allocates.</summary>
    [Fact]
    public void The_clock_judge_does_not_allocate()
    {
        var clock = new Clock();
        clock.Round();

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var round = 0; round < 50; round++)
            clock.Round();
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0, after - before);
        Assert.Equal(51 * 9, clock.WorkUnits);
        Assert.Equal(51 * 3, clock.Breaks);
    }

    private sealed class Clock : IJudgeContext
    {
        private readonly ClockJudge _judge = new(rings: false);
        private readonly double[] _reading = new double[Oscilloscope.Reading.Size];

        public Clock()
        {
            Field("grounded") = 1;
            _judge.Begin(this);
        }

        public int WorkUnits { get; private set; }

        public int Breaks { get; private set; }

        public long Now { get; private set; }

        public ReadOnlySpan<double> Reading => _reading;

        public NetValue Read(int pin) => NetValue.Z;

        public bool SharesPieceOfMetal(int pin, string partId, int otherPin) => true;

        public void StartTrial() { }

        public void WorkUnit() => WorkUnits++;

        public void Break(in Gap gap) => Breaks++;

        private ref double Field(string name) => ref _reading[Oscilloscope.Reading.Offset($"ch1-{name}")];

        private readonly int _rises = Oscilloscope.Reading.Offset("ch1-rises"), _period = Oscilloscope.Reading.Offset("ch1-period"),
            _dip = Oscilloscope.Reading.Offset("ch1-dip"), _span = Oscilloscope.Reading.Offset("ch1-span"),
            _span2 = Oscilloscope.Reading.Offset("ch2-span");

        /// <summary>Ten good periods, one that dips, a silence, then a ground moved far off and back.</summary>
        public void Round()
        {
            _reading[_span] = 200;
            _reading[_span2] = -1;
            for (var n = 0; n < 10; n++)
                Rise(5);
            Rise(4.6);
            Now += 50_000_000;
            _judge.Observe(this);
            _reading[_span] = 3000;
            _judge.Observe(this);
            _reading[_span] = 200;
            _judge.Observe(this);
        }

        private void Rise(double dip)
        {
            Now += 1000;
            _reading[_rises]++;
            _reading[_period] = 1000;
            _reading[_dip] = dip;
            _judge.Observe(this);
        }
    }
}
