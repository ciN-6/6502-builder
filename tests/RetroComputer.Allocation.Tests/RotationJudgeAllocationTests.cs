using RetroComputer.Modding;
using RetroComputer.Mods.Core;

namespace RetroComputer.Allocation.Tests;

public sealed class RotationJudgeAllocationTests
{
    /// <summary>The Rotation judge following a turn, a wrong pattern that breaks it, and a reflected start: nothing allocates.</summary>
    [Fact]
    public void The_Rotation_judge_does_not_allocate()
    {
        var leds = new Leds();
        leds.Round();

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var round = 0; round < 50; round++)
            leds.Round();
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0, after - before);
        Assert.Equal(51 * 10, leds.WorkUnits);
        Assert.Equal(51 * 2, leds.Breaks);
    }

    private sealed class Leds : IJudgeContext
    {
        private static readonly int[] Turn = [0x28, 0x14, 0x0A, 0x05, 0x02, 0x81, 0x40, 0xA0, 0x50];
        private readonly RotationJudge _judge = new();
        private int _pattern;

        public Leds() => _judge.Begin(this);

        public int WorkUnits { get; private set; }

        public int Breaks { get; private set; }

        public long Now { get; private set; }

        public ReadOnlySpan<double> Reading => [];

        public int Copies => RotationJudge.Leds;

        public NetValue Read(int pin) => ReadCopy(0, pin);

        public NetValue ReadCopy(int copy, int pin) =>
            pin == Led.Anode ? ((_pattern >> copy & 1) == 1 ? NetValue.Strong1 : NetValue.Strong0) : NetValue.Weak0;

        public double CurrentOfCopy(int copy, int element) => (_pattern >> copy & 1) == 1 ? 0.013 : 0;

        public void StartTrial() { }

        public void WorkUnit() => WorkUnits++;

        public void Break(in Gap gap) => Breaks++;

        /// <summary>$50, a turn, a pattern that breaks it, a reflected $0A and one step from it, then $00 as after a reset.</summary>
        public void Round()
        {
            Show(0x50);
            foreach (var pattern in Turn)
                Show(pattern);
            Show(0xFF);
            Show(0x0A);
            Show(0x14);
            Show(0x00);
        }

        private void Show(int pattern)
        {
            _pattern = pattern;
            Now += 1000;
            for (var led = 0; led < RotationJudge.Leds; led++)
                _judge.Observe(this);
        }
    }
}
