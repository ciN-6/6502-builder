using RetroComputer.Modding;
using RetroComputer.Mods.Core;

namespace RetroComputer.Allocation.Tests;

public sealed class BlinkJudgeAllocationTests
{
    /// <summary>The Blink judge reading alternations, a wrong pattern that breaks them, and the LEDs themselves: nothing allocates.</summary>
    [Fact]
    public void The_Blink_judge_and_the_LED_s_chip_do_not_allocate()
    {
        var leds = new Leds();
        leds.Round();

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var round = 0; round < 50; round++)
            leds.Round();
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0, after - before);
        Assert.Equal(51 * 10, leds.WorkUnits);
        Assert.Equal(51, leds.Breaks);
    }

    private sealed class Leds : IJudgeContext, IChipContext
    {
        private readonly BlinkJudge _judge = new();
        private readonly LedChip _chip = new();
        private int _pattern;

        public Leds() => _judge.Begin(this);

        public int WorkUnits { get; private set; }

        public int Breaks { get; private set; }

        public long Now { get; private set; }

        public ReadOnlySpan<double> Reading => [];

        Span<double> IChipContext.Reading => [];

        public SeededRandom Random { get; } = new(1);

        public int Copies => BlinkJudge.Leds;

        public NetValue Read(int pin) => ReadCopy(0, pin);

        public NetValue ReadCopy(int copy, int pin) =>
            pin == Led.Anode ? ((_pattern >> copy & 1) == 1 ? NetValue.Strong1 : NetValue.Strong0) : NetValue.Weak0;

        public double Current(int element) => CurrentOfCopy(0, element);

        public double CurrentOfCopy(int copy, int element) => (_pattern >> copy & 1) == 1 ? 0.013 : 0;

        public void Drive(int pin, NetValue value) { }

        public void Schedule(long delayNanoseconds, int eventId) { }

        public void SetVisual(int channel, double value) { }

        public void StartTrial() { }

        public void WorkUnit() => WorkUnits++;

        public void Break(in Gap gap) => Breaks++;

        /// <summary>Ten alternations, then a pattern that breaks them, then $00 as after a reset.</summary>
        public void Round()
        {
            Show(0x55);
            for (var n = 0; n < 10; n++)
                Show(n % 2 == 0 ? 0xAA : 0x55);
            Show(0x5F);
            Show(0x00);
        }

        private void Show(int pattern)
        {
            _pattern = pattern;
            Now += 1000;
            for (var led = 0; led < BlinkJudge.Leds; led++)
            {
                _chip.OnInputsChanged(this);
                _judge.Observe(this);
            }
        }
    }
}
