using RetroComputer.Modding;
using RetroComputer.Modding.Testing;
using RetroComputer.Mods.Core;

namespace RetroComputer.Allocation.Tests;

public sealed class WholeMessageJudgeAllocationTests
{
    /// <summary>The Whole message judge following a message written, a wrong character, an erased one and a screen out of range: nothing allocates.</summary>
    [Fact]
    public void The_Whole_message_judge_does_not_allocate()
    {
        var screen = new Screen();
        screen.Round();

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var round = 0; round < 50; round++)
            screen.Round();
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0, after - before);
        Assert.True(screen.WorkUnits > 51 * 12);
        Assert.True(screen.Breaks >= 51 * 2);
    }

    private sealed class Screen : IJudgeContext
    {
        private const string Expected = "Hello,  world!  ";
        private readonly IJudge _judge = ValidationTestBench.Configure(new WholeMessageValidation(), ("message", "Hello, \nworld!")).CreateJudge();
        private readonly double[] _reading = new double[Lcd8x2.Reading.Size];
        private readonly int _chars = Lcd8x2.Reading.Offset("chars");
        private readonly int _contrast = Lcd8x2.Reading.Offset("contrast");

        public Screen()
        {
            _reading[Lcd8x2.Reading.Offset("on")] = 1;
            _reading[_contrast] = 4.4;
            Clear();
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

        /// <summary>The screen cleared and the message written; a wrong character; a character erased; the screen turned out of range and back.</summary>
        public void Round()
        {
            Clear();
            for (var cell = 0; cell < 16; cell++)
                Set(cell, Expected[cell]);
            Set(1, 'x');
            Set(1, 'e');
            Set(1, ' ');
            _reading[_contrast] = 3;
            Set(1, 'e');
            _reading[_contrast] = 4.4;
            Set(1, 'e');
        }

        private void Clear()
        {
            for (var cell = 0; cell < 16; cell++)
                Set(cell, ' ');
        }

        private void Set(int cell, char character)
        {
            Now += 1_000_000;
            _reading[_chars + cell] = character;
            _judge.Observe(this);
        }
    }
}
