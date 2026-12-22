using RetroComputer.Modding;
using RetroComputer.Modding.Testing;
using RetroComputer.Mods.Core;

namespace RetroComputer.Allocation.Tests;

public sealed class ScrollingMessageJudgeAllocationTests
{
    private static readonly string[] Windows = ["Hello, w", "ello, wo", "llo, wor", "lo, worl", "o, world", ", world!"];

    /// <summary>The Scrolling message judge following a message, a wrong window, a screen out of range and a short window: nothing allocates.</summary>
    [Fact]
    public void The_Scrolling_message_judge_does_not_allocate()
    {
        var screen = new Screen();
        screen.Round();

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var round = 0; round < 50; round++)
            screen.Round();
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0, after - before);
        Assert.Equal(51 * 5, screen.WorkUnits);
        Assert.Equal(51 * 3, screen.Breaks);
    }

    private sealed class Screen : IJudgeContext
    {
        private readonly IJudge _judge = ValidationTestBench.Configure(new ScrollingMessageValidation(), ("message", "Hello, world!")).CreateJudge();
        private readonly double[] _reading = new double[Lcd8x1.Reading.Size];
        private readonly int _chars = Lcd8x1.Reading.Offset("chars");
        private readonly int _contrast = Lcd8x1.Reading.Offset("contrast");

        public Screen()
        {
            _reading[Lcd8x1.Reading.Offset("on")] = 1;
            _reading[_contrast] = 4.4;
            _judge.Begin(this);
        }

        public int WorkUnits { get; private set; }

        public int Breaks { get; private set; }

        public long Now { get; private set; }

        public ReadOnlySpan<double> Reading => _reading;

        public NetValue Read(int pin) => NetValue.Z;

        public void StartTrial() { }

        public void WorkUnit() => WorkUnits++;

        public void Break(in Gap gap) => Breaks++;

        /// <summary>The whole message, a wrong window, the screen turned out of range, the first window then one shift too soon.</summary>
        public void Round()
        {
            foreach (var window in Windows)
                Show(window, 300);
            Show("Hello, w", 300);
            Show("xxxxxxxx", 300);
            Show("Hello, w", 300);
            _reading[_contrast] = 3;
            Show("Hello, w", 300);
            _reading[_contrast] = 4.4;
            Show("Hello, w", 300);
            Show("ello, wo", 100);
        }

        private void Show(string window, long milliseconds)
        {
            Now += milliseconds * 1_000_000;
            for (var cell = 0; cell < Lcd8x1.Columns; cell++)
                _reading[_chars + cell] = window[cell];
            _judge.Observe(this);
        }
    }
}
