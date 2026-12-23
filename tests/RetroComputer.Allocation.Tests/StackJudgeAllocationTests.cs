using RetroComputer.Modding;
using RetroComputer.Mods.Core;

namespace RetroComputer.Allocation.Tests;

public sealed class StackJudgeAllocationTests
{
    /// <summary>
    /// The Stack validation's judge reading calls and returns, nested calls, a wrong stack pointer, a reset and an
    /// interrupt while a call waits, and cycles missed past the end of the Arduino Mega's ring: it allocates nothing.
    /// </summary>
    [Fact]
    public void The_Stack_judge_does_not_allocate()
    {
        var bus = new Bus();
        bus.Round();

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var round = 0; round < 50; round++)
            bus.Round();
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0, after - before);
        // Per round: two complete trials and three calls at $01FF that wait; the call at the wrong stack pointer, the one
        // that starts over, the reset and the cycles missed each break.
        Assert.Equal(51 * 7, bus.WorkUnits);
        Assert.Equal(51 * 4, bus.Breaks);
        Assert.Equal(51 * 5, bus.Starts);
    }

    private sealed class Bus : IJudgeContext
    {
        private readonly double[] _reading = new double[ArduinoMega.Reading.Size];
        private readonly StackJudge _judge = new();

        public Bus() => _judge.Begin(this);

        public int Starts { get; private set; }

        public int WorkUnits { get; private set; }

        public int Breaks { get; private set; }

        public long Now { get; private set; }

        public ReadOnlySpan<double> Reading => _reading;

        public NetValue Read(int pin) => NetValue.Z;

        public void StartTrial() => Starts++;

        public void WorkUnit() => WorkUnits++;

        public void Break(in Gap gap) => Breaks++;

        public void Round()
        {
            // A call, a nested one, their returns: a trial.
            Jsr(0x8000, 0xFF);
            Jsr(0x9000, 0xFD);
            Rts(0x9100, 0xFB);
            Rts(0x9001, 0xFD);
            // A call at the wrong stack pointer, which breaks, then a trial again; a pha, a pla, a brk and an interrupt in between.
            Jsr(0x8003, 0x80);
            Rts(0x9000, 0x7E);
            Cycle(0x8006, 0x48, 1);
            Cycle(0x8007, 0x00, 1);
            Cycle(0x01FF, 0x20, 0);
            Cycle(0x8007, 0x68, 1);
            Cycle(0x8008, 0x00, 1);
            Cycle(0x01FF, 0x00, 1);
            Cycle(0x0100, 0x00, 1);
            Jsr(0x8009, 0xFF);
            Cycle(0x8100, 0x00, 1);
            Cycle(0x8101, 0x20, 1);
            Cycle(0x01FD, 0x81, 0);
            Cycle(0x01FC, 0x02, 0);
            Cycle(0x01FB, 0x34, 0);
            Cycle(0xFFFE, 0x00, 1);
            Cycle(0xFFFF, 0x90, 1);
            Rts(0x9000, 0xFD);
            // A call at $01FF again while one waits, which starts over, then a reset which forgets it.
            Jsr(0x8000, 0xFF);
            Jsr(0x8003, 0xFF);
            Reset();
            // A call, then cycles the Arduino logged faster than the judge read them.
            Jsr(0x8000, 0xFF);
            for (var n = 0; n < 2 * ArduinoMega.RingLength; n++)
                Log(0x9000 + n, 0xEA, 1);
            _judge.Observe(this);
            Rts(0x9000, 0xFD);
        }

        private void Reset()
        {
            Cycle(0x1234, 0x00, 1);
            Cycle(0x1234, 0x00, 1);
            Cycle(0x01FF, 0x00, 1);
            Cycle(0x01FE, 0x00, 1);
            Cycle(0x01FD, 0x00, 1);
            Cycle(0xFFFC, 0x00, 1);
            Cycle(0xFFFD, 0x80, 1);
        }

        private void Jsr(int at, int s)
        {
            var returns = at + 2;
            Cycle(at, 0x20, 1);
            Cycle(at + 1, 0x00, 1);
            Cycle(0x0100 | s, 0x00, 1);
            Cycle(0x0100 | s, returns >> 8, 0);
            Cycle(0x0100 | ((s - 1) & 0xFF), returns & 0xFF, 0);
            Cycle(returns, 0x90, 1);
        }

        private void Rts(int at, int s)
        {
            Cycle(at, 0x60, 1);
            Cycle(at + 1, 0x00, 1);
            Cycle(0x0100 | s, 0x00, 1);
            Cycle(0x0100 | ((s + 1) & 0xFF), 0x00, 1);
            Cycle(0x0100 | ((s + 2) & 0xFF), 0x00, 1);
        }

        private void Cycle(int address, int data, int readWrite)
        {
            Log(address, data, readWrite);
            _judge.Observe(this);
        }

        private void Log(int address, int data, int readWrite)
        {
            var count = (long)_reading[ArduinoMega.CountOffset];
            var slot = (int)(count % ArduinoMega.RingLength);
            _reading[ArduinoMega.AddressOffset + slot] = address;
            _reading[ArduinoMega.DataOffset + slot] = data;
            _reading[ArduinoMega.ReadWriteOffset + slot] = readWrite;
            _reading[ArduinoMega.CountOffset] = count + 1;
            Now += 1000;
        }
    }
}
