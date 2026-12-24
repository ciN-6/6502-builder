using RetroComputer.Modding;

namespace RetroComputer.Mods.Core.Tests;

/// <summary>
/// The judge of the NOP validation, fed cycles written by hand into a reading laid out as the Arduino Mega's, one rising
/// edge of the clock after another.
/// </summary>
public sealed class NopJudgeTests
{
    private const int Read = 1, Write = 0;

    /// <summary>A reset: the stack reads the 65C02 makes, the vector at $FFFC–$FFFD pointing at $EAEA.</summary>
    private static readonly (int Address, int Data, int ReadWrite)[] Reset =
        [(0x01FF, 0xEA, Read), (0x01FE, 0xEA, Read), (0x01FD, 0xEA, Read), (0xFFFC, 0xEA, Read), (0xFFFD, 0xEA, Read)];

    private readonly Bus _bus = new();

    [Fact]
    public void Nothing_counts_before_a_reset_sequence()
    {
        // NOPs running from wherever the processor powered up, as good as they come, but with no reset seen.
        _bus.Nops(from: 0x1234, count: 40);

        Assert.Empty(_bus.Said);
    }

    [Fact]
    public void A_reset_sequence_opens_a_trial_at_the_fetch_from_the_vector()
    {
        _bus.Cycles(Reset);
        Assert.Empty(_bus.Said);

        _bus.Cycle(0xEAEA, 0xEA, Read);

        Assert.Equal(["start"], _bus.Said);
    }

    [Fact]
    public void A_NOP_is_a_work_unit_its_fetch_of_EA_a_read_then_the_next_fetch_one_address_further()
    {
        _bus.Cycles(Reset);
        _bus.Cycle(0xEAEA, 0xEA, Read);
        _bus.Cycle(0xEAEB, 0xEA, Read);
        Assert.Equal(["start"], _bus.Said);

        _bus.Cycle(0xEAEB, 0xEA, Read);

        Assert.Equal(["start", "unit"], _bus.Said);
    }

    [Fact]
    public void Sixteen_NOPs_after_a_reset_complete_a_trial()
    {
        _bus.Cycles(Reset);
        // Seventeen fetches: the first opens the trial, each of the sixteen after it ends a NOP.
        _bus.Nops(from: 0xEAEA, count: NopValidation.Length + 1);

        Assert.Equal(["start", .. Enumerable.Repeat("unit", NopValidation.Length)], _bus.Said);
        Assert.Equal(NopValidation.Length, new NopValidation().TrialLength);
    }

    [Fact]
    public void A_wrong_byte_breaks_the_trial()
    {
        _bus.Cycles(Reset);
        _bus.Nops(from: 0xEAEA, count: 3);

        _bus.Cycle(0xEAED, 0xA9, Read);

        Assert.Equal(["start", "unit", "unit", "break core.nop.gap.opcode 234 169"], _bus.Said);
    }

    [Fact]
    public void A_write_breaks_the_trial()
    {
        _bus.Cycles(Reset);
        _bus.Nops(from: 0xEAEA, count: 2);

        _bus.Cycle(0xEAEC, 0xEA, Write);

        Assert.Equal("break core.nop.gap.read-write 1 0", _bus.Said[^1]);
    }

    [Fact]
    public void A_jump_of_address_breaks_the_trial()
    {
        _bus.Cycles(Reset);
        _bus.Nops(from: 0xEAEA, count: 2);

        _bus.Cycle(0x8000, 0xEA, Read);

        Assert.Equal($"break core.nop.gap.address {0xEAEC} {0x8000}", _bus.Said[^1]);
    }

    [Fact]
    public void After_a_break_nothing_counts_until_another_reset_which_opens_a_new_trial()
    {
        _bus.Cycles(Reset);
        _bus.Nops(from: 0xEAEA, count: 2);
        _bus.Cycle(0x8000, 0xEA, Read);
        _bus.Nops(from: 0x8000, count: 5);
        Assert.Equal(["start", "unit", "break core.nop.gap.address 60140 32768"], _bus.Said);

        _bus.Cycles(Reset);
        _bus.Nops(from: 0xEAEA, count: 2);

        Assert.Equal(["start", "unit"], _bus.Said[^2..]);
    }

    [Fact]
    public void A_vector_read_with_a_write_or_out_of_order_is_no_reset()
    {
        _bus.Cycles([(0xFFFC, 0xEA, Write), (0xFFFD, 0xEA, Read), (0xEAEA, 0xEA, Read)]);
        _bus.Cycles([(0xFFFC, 0xEA, Read), (0x01FF, 0xEA, Read), (0xFFFD, 0xEA, Read), (0xEAEA, 0xEA, Read)]);
        _bus.Cycles([(0xFFFC, 0xEA, Read), (0xFFFD, 0xEA, Read), (0x1234, 0xEA, Read), (0x1235, 0xEA, Read)]);

        Assert.Empty(_bus.Said);
    }

    [Fact]
    public void The_vector_s_two_bytes_say_where_the_first_fetch_is()
    {
        _bus.Cycles([(0xFFFC, 0x00, Read), (0xFFFD, 0x80, Read)]);
        _bus.Nops(from: 0x8000, count: 2);

        Assert.Equal(["start", "unit"], _bus.Said);
    }

    [Fact]
    public void Cycles_logged_faster_than_the_judge_reads_them_break_the_trial()
    {
        _bus.Cycles(Reset);
        _bus.Nops(from: 0xEAEA, count: 1);

        _bus.Nops(from: 0xEAEB, count: ArduinoMega.RingLength, observeEach: false);

        Assert.Equal($"break core.nop.gap.missed {ArduinoMega.RingLength} {2 * ArduinoMega.RingLength}", _bus.Said[1]);
    }

    [Fact]
    public void Cycles_the_sketch_missed_while_reading_break_the_trial_and_say_how_many()
    {
        var bus = new ArduinoBus(new NopJudge());
        bus.Cycles(Reset);
        bus.Cycle(0xEAEA, 0xEA, Read);

        bus.Miss(99);
        bus.Cycle(0xEB1C, 0xEA, Read);

        Assert.Equal(["start", "break core.nop.gap.too-fast 0 99"], bus.Said);
    }

    [Fact]
    public void The_judge_watches_the_Arduino_Mega_and_counts_work_units_per_second()
    {
        var validation = new NopValidation();

        Assert.Equal(("core.nop", "core.arduino-mega"), (validation.Id, validation.InterfacePart));
        Assert.Equal("core.validation.nop", validation.NameKey);
        Assert.Equal(["work-units-per-second"], validation.Metrics.Select(metric => metric.Id));
        Assert.Equal(5, validation.Metrics[0].Measure(new TrialMeasure(16, 1_000_000_000, 4_200_000_000)), 9);
        Assert.Null(((IValidation)validation).CreateGenerator());
    }

    /// <summary>The Arduino's reading, written cycle by cycle, and a judge that observes it after each one.</summary>
    private sealed class Bus : IJudgeContext
    {
        private readonly double[] _reading = new double[ArduinoMega.Reading.Size];
        private readonly NopJudge _judge = new();

        public Bus() => _judge.Begin(this);

        public List<string> Said { get; } = [];

        public long Now { get; private set; }

        public ReadOnlySpan<double> Reading => _reading;

        public NetValue Read(int pin) => NetValue.Z;

        public void StartTrial() => Said.Add("start");

        public void WorkUnit() => Said.Add("unit");

        public void Break(in Gap gap) => Said.Add($"break {gap.Key} {gap.Expected} {gap.Received}");

        public void Cycle(int address, int data, int readWrite, bool observe = true)
        {
            var count = (long)_reading[ArduinoMega.CountOffset];
            var slot = (int)(count % ArduinoMega.RingLength);
            _reading[ArduinoMega.AddressOffset + slot] = address;
            _reading[ArduinoMega.DataOffset + slot] = data;
            _reading[ArduinoMega.ReadWriteOffset + slot] = readWrite;
            _reading[ArduinoMega.CountOffset] = count + 1;
            Now += 100_000_000;
            if (observe)
                _judge.Observe(this);
        }

        public void Cycles(IEnumerable<(int Address, int Data, int ReadWrite)> cycles)
        {
            foreach (var (address, data, readWrite) in cycles)
                Cycle(address, data, readWrite);
        }

        /// <summary>NOPs from an address, as the 65C02 runs them: the fetch, then a read of the next address.</summary>
        public void Nops(int from, int count, bool observeEach = true)
        {
            for (var n = 0; n < count; n++)
            {
                Cycle(from + n, NopJudge.Nop, NopJudgeTests.Read, observeEach);
                Cycle(from + n + 1, NopJudge.Nop, NopJudgeTests.Read, observeEach);
            }
            if (!observeEach)
                _judge.Observe(this);
        }
    }
}
