using RetroComputer.Modding;
using RetroComputer.Mods.Core;

namespace RetroComputer.Allocation.Tests;

public sealed class SubroutineJudgeAllocationTests
{
    /// <summary>
    /// The Subroutines validation's judge reading calls and returns, nested calls, a wrong return address, a return on an
    /// address nothing wrote, a pha, an interrupt, a reset and cycles missed past the end of the Arduino Mega's ring: it
    /// allocates nothing.
    /// </summary>
    [Fact]
    public void The_Subroutines_judge_does_not_allocate()
    {
        var bus = new Bus();
        bus.Round();

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var round = 0; round < 50; round++)
            bus.Round();
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0, after - before);
        // Per round: three returns that read back what was written, one that reads another address, which breaks, and the
        // cycles missed, which break.
        Assert.Equal(51 * 3, bus.WorkUnits);
        Assert.Equal(51 * 2, bus.Breaks);
        Assert.Equal(51 * 2, bus.Starts);
    }

    private sealed class Bus : IJudgeContext
    {
        private readonly double[] _reading = new double[ArduinoMega.Reading.Size];
        private readonly SubroutineJudge _judge = new();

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
            // A call, a nested one, their returns reading back what was written: two work units (the trial opens).
            Jsr(0x8000, 0xFF);
            Jsr(0x9000, 0xFD);
            Rts(0x9100, 0xFB, 0x02, 0x90);
            Rts(0x9002, 0xFD, 0x02, 0x80);
            // A return on addresses nothing wrote since the reset: ignored.
            Reset();
            Rts(0x9000, 0x40, 0x12, 0x34);
            // A pha on the stack, an interrupt, a pla and a brk in between.
            Jsr(0x8003, 0xFF);
            Cycle(0x8006, 0x48, 1);
            Cycle(0x8007, 0x00, 1);
            Cycle(0x01FE, 0x20, 0);
            Cycle(0x8007, 0x68, 1);
            Cycle(0x8008, 0x00, 1);
            Cycle(0x01FE, 0x00, 1);
            Cycle(0x01FF, 0x00, 1);
            Cycle(0x8100, 0x00, 1);
            Cycle(0x8101, 0x20, 1);
            Cycle(0x01FD, 0x81, 0);
            Cycle(0x01FC, 0x02, 0);
            Cycle(0x01FB, 0x34, 0);
            Cycle(0xFFFE, 0x00, 1);
            Cycle(0xFFFF, 0x90, 1);
            // The return finds the byte the pha wrote: a work unit; one that reads another address breaks.
            Rts(0x9000, 0xFD, 0x20, 0x80);
            Jsr(0x8000, 0xFF);
            Rts(0x9000, 0xFD, 0x8D, 0x8D);
            // A call, then cycles the Arduino logged faster than the judge read them: they break.
            Jsr(0x8000, 0xFF);
            for (var n = 0; n < 2 * ArduinoMega.RingLength; n++)
                Log(0x9000 + n, 0xEA, 1);
            _judge.Observe(this);
            Rts(0x9000, 0xFD, 0x02, 0x80);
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

        private void Rts(int at, int s, int low, int high)
        {
            Cycle(at, 0x60, 1);
            Cycle(at + 1, 0x00, 1);
            Cycle(0x0100 | s, 0x00, 1);
            Cycle(0x0100 | ((s + 1) & 0xFF), low, 1);
            Cycle(0x0100 | ((s + 2) & 0xFF), high, 1);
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
