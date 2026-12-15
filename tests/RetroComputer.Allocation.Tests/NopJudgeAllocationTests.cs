using RetroComputer.Modding;
using RetroComputer.Mods.Core;

namespace RetroComputer.Allocation.Tests;

public sealed class NopJudgeAllocationTests
{
    /// <summary>
    /// The NOP validation's judge reading resets, streaks of NOPs and the bytes, writes and jumps that break them, from
    /// the Arduino Mega's reading past the end of its ring: it allocates nothing.
    /// </summary>
    [Fact]
    public void The_NOP_judge_does_not_allocate()
    {
        var bus = new Bus();
        bus.Round();

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var round = 0; round < 50; round++)
            bus.Round();
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0, after - before);
        Assert.Equal(51 * NopValidation.Length, bus.WorkUnits);
        // Each reset after a NOP breaks the streak running, as do the byte, the write and the jump.
        Assert.Equal(51 * 4, bus.Breaks);
    }

    private sealed class Bus : IJudgeContext
    {
        private readonly double[] _reading = new double[ArduinoMega.Reading.Size];
        private readonly NopJudge _judge = new();

        public Bus() => _judge.Begin(this);

        public int WorkUnits { get; private set; }

        public int Breaks { get; private set; }

        public long Now { get; private set; }

        public ReadOnlySpan<double> Reading => _reading;

        public NetValue Read(int pin) => NetValue.Z;

        public void StartStreak() { }

        public void WorkUnit() => WorkUnits++;

        public void Break(in Gap gap) => Breaks++;

        /// <summary>A reset and a streak of NOPs, then a wrong byte, a write and a jump, each after another reset.</summary>
        public void Round()
        {
            Reset();
            Nops(NopValidation.Length + 1);
            Reset();
            Nops(1);
            Cycle(0xEAEB, 0xA9, 1);
            Reset();
            Nops(1);
            Cycle(0xEAEB, 0xEA, 0);
            Reset();
            Nops(1);
            Cycle(0x8000, 0xEA, 1);
        }

        private void Reset()
        {
            Cycle(0x01FF, 0xEA, 1);
            Cycle(0xFFFC, 0xEA, 1);
            Cycle(0xFFFD, 0xEA, 1);
        }

        private void Nops(int count)
        {
            for (var n = 0; n < count; n++)
            {
                Cycle(0xEAEA + n, NopJudge.Nop, 1);
                Cycle(0xEAEB + n, NopJudge.Nop, 1);
            }
        }

        private void Cycle(int address, int data, int readWrite)
        {
            var count = (long)_reading[ArduinoMega.CountOffset];
            var slot = (int)(count % ArduinoMega.RingLength);
            _reading[ArduinoMega.AddressOffset + slot] = address;
            _reading[ArduinoMega.DataOffset + slot] = data;
            _reading[ArduinoMega.ReadWriteOffset + slot] = readWrite;
            _reading[ArduinoMega.CountOffset] = count + 1;
            Now += 1000;
            _judge.Observe(this);
        }
    }
}
