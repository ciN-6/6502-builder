using RetroComputer.Modding;
using RetroComputer.Modding.Testing;
using RetroComputer.Mods.Core.Cpu;

namespace RetroComputer.Mods.Core.Tests;

/// <summary>
/// The judges of the ringing clock and the clean clock, reading a real oscilloscope on the part test bench: edges are handed
/// to its probe, and the test says which tips lie on the row of the processor's clock pin.
/// </summary>
public sealed class ClockJudgeTests
{
    private const double MilsPerCentimetre = 1000 / 2.54;
    private const long Microsecond = 1000, Millisecond = 1_000_000;

    private static EdgeShape Oscillator(double centimetres) => new(3, 70, centimetres * MilsPerCentimetre);

    private static readonly EdgeShape ClockModuleShape = new(100, 0, 1000);

    [Theory]
    [InlineData("100-mhz", 8, false)]
    [InlineData("100-mhz", 25, true)]
    [InlineData("200-mhz", 8, false)]
    [InlineData("200-mhz", 25, true)]
    public void A_long_wire_rings_and_a_short_one_is_clean_at_both_grades(string grade, double centimetres, bool rings)
    {
        var (ringing, clean) = (new Bed(new RingingClockValidation(), grade), new Bed(new CleanClockValidation(), grade));

        ringing.Wave(Microsecond, 1100, Oscillator(centimetres));
        clean.Wave(Microsecond, 1100, Oscillator(centimetres));

        Assert.Equal((rings ? 1 : 0, rings ? 0 : 1), (ringing.Trials, clean.Trials));
        var (failed, gap) = rings ? (clean, ClockJudge.RingingGap) : (ringing, ClockJudge.NoDipGap);
        Assert.Equal((gap, 4750), (failed.LastGap!.Value.Key, failed.LastGap.Value.Expected));
        Assert.Equal(rings, failed.LastGap.Value.Received < 4750);
    }

    [Fact]
    public void A_trial_is_1000_periods_of_a_clock_at_1_MHz()
    {
        var bed = new Bed(new CleanClockValidation());

        bed.Wave(Microsecond, 1000, Oscillator(8));
        Assert.Equal(0, bed.Trials);

        bed.Wave(Microsecond, 1, Oscillator(8));
        Assert.Equal(1, bed.Trials);
        Assert.Null(bed.LastGap);
    }

    [Theory]
    [InlineData(1010, true)]
    [InlineData(990, true)]
    [InlineData(1011, false)]
    [InlineData(989, false)]
    public void The_period_is_1000_ns_within_1_percent(long period, bool counts)
    {
        var bed = new Bed(new CleanClockValidation());

        bed.Wave(period, 1100, Oscillator(8));

        Assert.Equal(counts ? 1 : 0, bed.Trials);
        if (!counts)
            Assert.Equal((ClockJudge.FrequencyGap, 1_000_000L), (bed.LastGap!.Value.Key, bed.LastGap.Value.Expected));
    }

    [Theory]
    [InlineData(2_000_000, 500)]
    [InlineData(100_000_000, 10)]
    public void A_clock_module_passes_neither_and_is_told_its_frequency(long period, long hertz)
    {
        foreach (var validation in (IValidation[])[new RingingClockValidation(), new CleanClockValidation()])
        {
            var bed = new Bed(validation);

            bed.Wave(period, 20, ClockModuleShape);

            Assert.Equal(0, bed.Trials);
            Assert.Equal(new Gap(ClockJudge.FrequencyGap, 1_000_000, hertz), bed.LastGap);
        }
    }

    [Fact]
    public void A_ground_more_than_2_cm_from_the_tip_passes_neither()
    {
        foreach (var (validation, centimetres) in new (IValidation, double)[] { (new RingingClockValidation(), 25), (new CleanClockValidation(), 8) })
        {
            var bed = new Bed(validation, span: 3000);

            bed.Wave(Microsecond, 1100, Oscillator(centimetres));

            Assert.Equal(0, bed.Trials);
            Assert.Equal(new Gap(ClockJudge.FarGroundGap, 20, 76), bed.LastGap);
        }
    }

    [Theory]
    [InlineData(787, true)]
    [InlineData(788, false)]
    public void Tip_and_ground_may_be_2_cm_apart(double span, bool counts)
    {
        var bed = new Bed(new CleanClockValidation(), span: span);

        bed.Wave(Microsecond, 1100, Oscillator(8));

        Assert.Equal(counts ? 1 : 0, bed.Trials);
    }

    [Theory]
    [InlineData(-1, NetValue.Strong0)]
    [InlineData(200, NetValue.Strong1)]
    public void A_ground_unplaced_or_not_on_0_V_is_said(double span, NetValue ground)
    {
        var bed = new Bed(new CleanClockValidation(), span: span, ground: ground);

        bed.Wave(Microsecond, 100, Oscillator(8));

        Assert.Equal(0, bed.Trials);
        Assert.Equal(ClockJudge.GroundGap, bed.LastGap!.Value.Key);
    }

    [Fact]
    public void A_tip_off_the_row_of_PHI2_is_said()
    {
        var bed = new Bed(new CleanClockValidation(), onClock: 0);

        bed.Wave(Microsecond, 1100, Oscillator(8));

        Assert.Equal(0, bed.Trials);
        Assert.Equal(ClockJudge.ProbeGap, bed.LastGap!.Value.Key);
    }

    [Fact]
    public void A_processor_powered_on_after_the_judge_began_is_judged()
    {
        var bed = new Bed(new CleanClockValidation(), onClock: 0);

        bed.OnClock = Oscilloscope.Tip1;
        bed.Wave(Microsecond, 1100, Oscillator(8));

        Assert.Equal(1, bed.Trials);
    }

    [Fact]
    public void The_second_channel_judges_as_well_as_the_first()
    {
        var bed = new Bed(new CleanClockValidation(), onClock: Oscilloscope.Tip2, probe: "ch2");

        bed.Wave(Microsecond, 1100, Oscillator(8));

        Assert.Equal(1, bed.Trials);
    }

    [Fact]
    public void A_clock_that_is_not_there_is_said_after_10_ms_and_so_is_one_that_stops_in_a_trial()
    {
        var bed = new Bed(new CleanClockValidation());

        bed.Advance(100 * Millisecond);
        Assert.Equal(ClockJudge.NoClockGap, bed.LastGap!.Value.Key);

        bed.Wave(Microsecond, 600, Oscillator(8));
        bed.Advance(100 * Millisecond);
        bed.Wave(Microsecond, 600, Oscillator(8));

        Assert.Equal(0, bed.Trials);
        Assert.Equal(ClockJudge.NoClockGap, bed.LastGap!.Value.Key);
    }

    private sealed class Bed : IJudgeContext
    {
        private readonly PartTestBench _bench = new(1);
        private readonly BenchPart _oscilloscope;
        private readonly IJudge _judge;
        private readonly int _length;
        private readonly string _probe;
        private bool _open;
        private int _progress;

        public Bed(IValidation validation, string grade = "100-mhz", double span = 200, NetValue ground = NetValue.Strong0,
            int onClock = Oscilloscope.Tip1, string probe = "ch1")
        {
            (OnClock, _probe, _length) = (onClock, probe, validation.TrialLength);
            _oscilloscope = _bench.Place(Oscilloscope.Data, new Oscilloscope(), grade);
            var (tip, earth) = (_bench.AddNet(), _bench.AddNet());
            var channel = probe == "ch1" ? 0 : 1;
            _bench.Connect(_oscilloscope, Oscilloscope.Data.Probes[channel].TipPin, tip);
            _bench.Connect(_oscilloscope, Oscilloscope.Data.Probes[channel].GroundPin, earth);
            _bench.Drive(earth, ground);
            _bench.SetProbe(_oscilloscope, probe, span, new EdgeShape(100, 0, 0));
            _judge = validation.CreateJudge();
            _judge.Begin(this);
        }

        /// <summary>The tip pin on the row of a powered processor's clock pin; 0 for none.</summary>
        public int OnClock { get; set; }

        public int Trials { get; private set; }

        public Gap? LastGap { get; private set; }

        /// <summary>Periods of a square wave at the tip, the judge called after each edge, as the engine does.</summary>
        public void Wave(long periodNanoseconds, int periods, EdgeShape shape)
        {
            for (var i = 0; i < periods; i++)
            {
                _bench.Signal(_oscilloscope, _probe, new SignalEdge(_bench.Now, 0, 5, shape));
                _judge.Observe(this);
                _bench.Advance(periodNanoseconds / 2);
                _bench.Signal(_oscilloscope, _probe, new SignalEdge(_bench.Now, 5, 0, shape));
                _judge.Observe(this);
                _bench.Advance(periodNanoseconds - periodNanoseconds / 2);
            }
        }

        /// <summary>Time with no edge, the judge called every 50 ms, as the oscilloscope's tick calls it.</summary>
        public void Advance(long nanoseconds)
        {
            for (var left = nanoseconds; left > 0; left -= 50 * Millisecond)
            {
                _bench.Advance(Math.Min(left, 50 * Millisecond));
                _judge.Observe(this);
            }
        }

        public long Now => _bench.Now;

        public ReadOnlySpan<double> Reading => _bench.Reading(_oscilloscope);

        public NetValue Read(int pin) => NetValue.Z;

        public bool SharesPieceOfMetal(int pin, string partId, int otherPin) =>
            pin == OnClock && partId == W65C02S.Data.Id && otherPin == 37;

        public void StartTrial() => _open = true;

        public void WorkUnit()
        {
            if (!_open || ++_progress < _length) return;
            Trials++;
            _progress = 0;
        }

        public void Break(in Gap gap)
        {
            LastGap = gap;
            (_open, _progress) = (false, 0);
        }
    }
}
