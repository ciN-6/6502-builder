using RetroComputer.Modding;
using RetroComputer.Modding.Testing;

namespace RetroComputer.Mods.Core.Tests;

/// <summary>The oscilloscope on the part test bench: what it captures and measures of the signals at its probes' tips.</summary>
public sealed class OscilloscopeTests
{
    private const double MilsPerCentimetre = 1000 / 2.54;

    /// <summary>The time base's positions.</summary>
    private const int Ns5 = 2, Ns10 = 3, Ns100 = 6, Us1 = 9, Us50 = 14, Us100 = 15, Us500 = 17, Ms1 = 18, Ms5 = 20;

    /// <summary>What a 1.9 V bounce of 10 ns reaches through 100 MHz, as the finest time base draws it.</summary>
    private const double BounceVolts = 1.67;

    private sealed class Bed
    {
        public PartTestBench Bench { get; } = new(1);
        public BenchPart Scope { get; }
        public BenchNet Tip { get; }
        public BenchNet Ground { get; }

        public Bed(string grade = "100-mhz", double span = 200)
        {
            Scope = Bench.Place(Oscilloscope.Data, new Oscilloscope(), grade);
            (Tip, Ground) = (Bench.AddNet(), Bench.AddNet());
            Bench.Connect(Scope, Oscilloscope.Tip1, Tip);
            Bench.Connect(Scope, Oscilloscope.Ground1, Ground);
            Bench.Drive(Ground, NetValue.Strong0);
            Bench.SetProbe(Scope, "ch1", span, new EdgeShape(100, 0, 0));
        }

        public void Set(string control, int value) => Bench.SetControl(Scope, control, value);

        public double Read(string field, int index = 0) => Bench.Reading(Scope)[Oscilloscope.Reading.Offset(field) + index];

        public double[] Columns(string field) => Bench.Reading(Scope).Slice(Oscilloscope.Reading.Offset(field), Oscilloscope.Columns).ToArray();

        /// <summary>A square wave on the tip, by edges handed to the probe: high from the start of each period, for a time.</summary>
        public void Wave(long periodNanoseconds, long highNanoseconds, int periods, EdgeShape shape)
        {
            for (var i = 0; i < periods; i++)
            {
                Bench.Signal(Scope, "ch1", new SignalEdge(Bench.Now, 0, 5, shape));
                Bench.Advance(highNanoseconds);
                Bench.Signal(Scope, "ch1", new SignalEdge(Bench.Now, 5, 0, shape));
                Bench.Advance(periodNanoseconds - highNanoseconds);
            }
        }
    }

    private static readonly EdgeShape ClockModuleShape = new(100, 0, 1000);

    private static EdgeShape Oscillator(double centimetres) => new(3, 70, centimetres * MilsPerCentimetre);

    [Fact]
    public void Its_data_is_its_part_file_s_two_probes_two_grades_and_reading()
    {
        var data = Oscilloscope.Data;

        Assert.Equal([("ch1", 1, 2), ("ch2", 3, 4)], data.Probes.Select(probe => (probe.Id, probe.TipPin, probe.GroundPin)));
        Assert.Equal([(100.0, 10000), (200.0, 25000)], data.Grades.Select(grade => (grade.Quantities[0].Value, grade.Price.Cents)));
        Assert.True(data.IsEquipment);
        Assert.Equal(21, data.Controls[Oscilloscope.TimeBase].ValueCount);
    }

    [Fact]
    public void A_clock_module_s_500_Hz_shows_at_its_frequency_with_a_rise_of_100_ns()
    {
        var bed = new Bed();
        bed.Set("timebase", Ms1);

        bed.Wave(2_000_000, 1_000_000, 30, ClockModuleShape);

        Assert.Equal(500, bed.Read("ch1-frequency"), 0.01);
        Assert.Equal(100, bed.Read("ch1-rise"), 1.0);
        Assert.Equal((0.0, 5.0), (Math.Round(bed.Read("ch1-lowest"), 2), Math.Round(bed.Read("ch1-highest"), 2)));
        Assert.Equal(Oscilloscope.Triggered, bed.Read("state"));
        // The crossing of the level where the trigger position says: a fifth of the screen.
        Assert.Equal(100, bed.Read("trigger-column"));
        Assert.True(bed.Columns("ch1-max")[98] < 1);
        Assert.True(bed.Columns("ch1-min")[102] > 4);
    }

    [Fact]
    public void At_1_ms_a_division_every_column_that_holds_an_edge_is_where_the_clock_has_one_the_first_column_included()
    {
        var bed = new Bed();
        bed.Set("timebase", Ms1);

        bed.Wave(2_000_000, 1_000_000, 30, ClockModuleShape);

        // The trigger at column 100, a period 100 columns long: the rising edge one period earlier is in column 0,
        // on the left edge of the screen, and no column shows an edge the clock does not have.
        var (min, max) = (bed.Columns("ch1-min"), bed.Columns("ch1-max"));
        var edges = Enumerable.Range(0, Oscilloscope.Columns).Where(k => max[k] - min[k] > 4).ToArray();
        Assert.Equal([0, 50, 100, 150, 200, 250, 300, 350, 400, 450], edges);
    }

    [Fact]
    public void A_fast_edge_is_drawn_slower_at_100_MHz_than_at_200_MHz()
    {
        double Rise(string grade)
        {
            var bed = new Bed(grade);
            bed.Set("timebase", Ns5);
            bed.Wave(20_000_000, 10_000_000, 2, Oscillator(0));
            return bed.Read("ch1-rise");
        }

        var (slow, fast) = (Rise("100-mhz"), Rise("200-mhz"));

        Assert.InRange(slow, 4, 5.5);
        Assert.InRange(fast, 3, 4);
    }

    [Theory]
    [InlineData("100-mhz", 15, 4.90)]
    [InlineData("100-mhz", 25, 4.74)]
    [InlineData("100-mhz", 30, 4.65)]
    [InlineData("200-mhz", 20, 4.74)]
    public void The_dip_of_a_long_wire_is_smaller_seen_through_the_bandwidth(string grade, double centimetres, double volts)
    {
        var bed = new Bed(grade);

        bed.Wave(1000, 500, 1, Oscillator(centimetres));

        Assert.Equal(volts, bed.Read("ch1-dip"), 0.02);
    }

    [Theory]
    [InlineData(Ms5)]
    [InlineData(Us500)]
    [InlineData(Ms1)]
    public void A_pulse_far_shorter_than_a_column_stays_visible(int timeBase)
    {
        var bed = new Bed();
        bed.Set("timebase", timeBase);
        bed.Set("trigger-mode", Oscilloscope.Normal);
        bed.Bench.Advance(60_000_000);

        bed.Bench.Signal(bed.Scope, "ch1", new SignalEdge(bed.Bench.Now, 0, 5, Oscillator(0)));
        bed.Bench.Advance(30);
        bed.Bench.Signal(bed.Scope, "ch1", new SignalEdge(bed.Bench.Now, 5, 0, Oscillator(0)));
        bed.Bench.Advance(60_000_000);

        var (max, min) = (bed.Columns("ch1-max"), bed.Columns("ch1-min"));
        Assert.Single(Enumerable.Range(0, Oscilloscope.Columns), k => max[k] > 4.5);
        Assert.Equal(0, min.Max(), 0.01);
    }

    [Theory]
    [InlineData(Ns10)]
    [InlineData(Ns100)]
    [InlineData(Us1)]
    [InlineData(Us50)]
    [InlineData(Us100)]
    [InlineData(Ms1)]
    public void A_bounce_of_10_ns_has_the_same_maximum_at_every_time_base(int timeBase)
    {
        var bed = new Bed();
        bed.Set("timebase", timeBase);
        bed.Set("trigger-mode", Oscilloscope.Normal);
        bed.Set("trigger-level", 20);
        bed.Bench.Advance(60_000_000);

        // As the engine tells it: up, and back down 10 ns later, at once.
        var shape = new EdgeShape(8, 50, 0);
        bed.Bench.Signal(bed.Scope, "ch1", new SignalEdge(bed.Bench.Now, 0, 1.9, shape));
        bed.Bench.Signal(bed.Scope, "ch1", new SignalEdge(bed.Bench.Now + 10, 1.9, 0, shape));
        bed.Bench.Advance(60_000_000);

        Assert.Equal(1, bed.Read("capture"));
        Assert.Equal(BounceVolts, bed.Read("ch1-highest"), 0.02);
    }

    [Theory]
    [InlineData(Ns100)]
    [InlineData(Ms1)]
    public void An_edge_an_older_one_is_still_rising_under_reads_no_higher_at_one_time_base_than_at_another(int timeBase)
    {
        var bed = new Bed();
        bed.Set("timebase", timeBase);
        bed.Set("trigger-mode", Oscilloscope.Normal);
        bed.Set("trigger-level", 4);
        bed.Bench.Advance(60_000_000);

        // A slow rise, and while it lasts two quick edges, the first over before the second starts.
        bed.Bench.Signal(bed.Scope, "ch1", new SignalEdge(bed.Bench.Now, 0, 5, new EdgeShape(1000, 0, 0)));
        bed.Bench.Advance(100);
        bed.Bench.Signal(bed.Scope, "ch1", new SignalEdge(bed.Bench.Now, 5, 4, new EdgeShape(3, 0, 0)));
        bed.Bench.Advance(200);
        bed.Bench.Signal(bed.Scope, "ch1", new SignalEdge(bed.Bench.Now, 4, 0, new EdgeShape(3, 0, 0)));
        bed.Bench.Advance(60_000_000);

        Assert.InRange(bed.Read("ch1-highest"), 0.2, 1.5);
    }

    [Fact]
    public void A_busy_line_at_50_us_a_division_is_drawn_from_the_left_edge()
    {
        var bed = new Bed();
        bed.Set("timebase", Us50);
        bed.Set("trigger-position", 100);
        bed.Bench.Advance(20_000_000);

        // 1 MHz with a bounce up and back in each half: six edges a cycle, over more than the screen's 500 us.
        var shape = Oscillator(0);
        for (var cycle = 0; cycle < 600; cycle++)
        {
            // Armed once it has run longer than the screen: what is on the left was read.
            if (cycle == 520)
                bed.Set("trigger-mode", Oscilloscope.Single);
            foreach (var level in (ReadOnlySpan<double>)[5, 0])
            {
                bed.Bench.Signal(bed.Scope, "ch1", new SignalEdge(bed.Bench.Now, 5 - level, level, shape));
                bed.Bench.Advance(200);
                bed.Bench.Signal(bed.Scope, "ch1", new SignalEdge(bed.Bench.Now, level, level + 1, shape));
                bed.Bench.Advance(10);
                bed.Bench.Signal(bed.Scope, "ch1", new SignalEdge(bed.Bench.Now, level + 1, level, shape));
                bed.Bench.Advance(290);
            }
        }

        // Each column lasts a whole cycle: the first one swings as far as any.
        Assert.Equal((double)Oscilloscope.Held, bed.Read("state"));
        Assert.True(bed.Columns("ch1-max")[0] > 4);
        Assert.True(bed.Columns("ch1-min")[0] < 1);
    }

    [Fact]
    public void Auto_draws_with_no_crossing_Normal_waits_for_one_and_Single_holds_until_armed()
    {
        var bed = new Bed();
        bed.Bench.Advance(49_000_000);
        Assert.Equal(0, bed.Read("capture"));
        bed.Bench.Advance(2_000_000);
        Assert.Equal((1.0, (double)Oscilloscope.Running, -1.0), (bed.Read("capture"), bed.Read("state"), bed.Read("trigger-column")));

        bed.Set("trigger-mode", Oscilloscope.Normal);
        var before = bed.Read("capture");
        bed.Bench.Advance(200_000_000);
        Assert.Equal(before, bed.Read("capture"));

        bed.Set("trigger-mode", Oscilloscope.Single);
        bed.Wave(2_000_000, 1_000_000, 100, ClockModuleShape);
        Assert.Equal((before + 1, (double)Oscilloscope.Held), (bed.Read("capture"), bed.Read("state")));

        bed.Set("arm", 1);
        bed.Set("arm", 0);
        bed.Wave(2_000_000, 1_000_000, 100, ClockModuleShape);
        Assert.Equal(before + 2, bed.Read("capture"));
    }

    [Theory]
    [InlineData(Us500, Ms1)]
    [InlineData(Us1, Ms1)]
    public void A_Single_armed_across_a_change_of_time_base_holds_only_what_the_probe_read(int from, int to)
    {
        var bed = new Bed();
        bed.Set("timebase", from);
        bed.Wave(2_000_000, 1_000_000, 10, ClockModuleShape);
        bed.Set("trigger-mode", Oscilloscope.Single);

        bed.Set("timebase", to);
        bed.Wave(2_000_000, 1_000_000, 20, ClockModuleShape);

        // 2 ms before the trigger at column 100: the pulse before is there, high from column 0 to 50, then low.
        Assert.Equal((double)Oscilloscope.Held, bed.Read("state"));
        Assert.Equal((5.0, 0.0), (Math.Round(bed.Columns("ch1-min")[25], 2), Math.Round(bed.Columns("ch1-max")[75], 2)));
    }

    [Fact]
    public void Auto_draws_nothing_older_than_the_time_base_just_chosen()
    {
        var bed = new Bed();
        bed.Set("trigger-edge", 1);
        bed.Set("timebase", Us500);
        bed.Bench.Advance(48_000_000);
        bed.Bench.Signal(bed.Scope, "ch1", new SignalEdge(bed.Bench.Now, 0, 5, ClockModuleShape));
        bed.Bench.Advance(1_000_000);
        bed.Set("timebase", Ms1);

        // The tick at 50 ms comes 1 ms after the change, its screen 10 ms long: nothing is drawn yet.
        bed.Bench.Advance(2_000_000);
        Assert.Equal(0, bed.Read("capture"));

        bed.Bench.Advance(50_000_000);
        Assert.Equal((1.0, 5.0), (bed.Read("capture"), Math.Round(bed.Columns("ch1-min")[0], 2)));
    }

    [Fact]
    public void The_measures_of_a_capture_held_stay_with_it_while_the_live_ones_go_on_for_the_judges()
    {
        var bed = new Bed();
        bed.Set("trigger-mode", Oscilloscope.Single);
        bed.Bench.Advance(20_000_000);
        bed.Wave(2_000_000, 1_000_000, 10, Oscillator(30));
        var held = (bed.Read("ch1-highest"), bed.Read("ch1-captured-dip"), bed.Read("ch1-captured-grounded"));
        Assert.Equal((4.65, 1.0), (Math.Round(held.Item2, 2), held.Item3));

        // The wire shortened, then the probe's ground taken off: the image is held, its measures with it.
        bed.Wave(2_000_000, 1_000_000, 5, Oscillator(0));
        Assert.Equal(5, bed.Read("ch1-dip"), 0.01);
        bed.Bench.Drive(bed.Ground, NetValue.Strong1);
        Assert.Equal(0, bed.Read("ch1-grounded"));

        Assert.Equal(held, (bed.Read("ch1-highest"), bed.Read("ch1-captured-dip"), bed.Read("ch1-captured-grounded")));
    }

    [Theory]
    [InlineData("rising", 0, 0.0, 5.0)]
    [InlineData("falling", 1, 5.0, 0.0)]
    public void The_trigger_takes_the_edge_of_the_slope_chosen(string slope, int value, double before, double after)
    {
        Assert.NotNull(slope);
        var bed = new Bed();
        bed.Set("timebase", Ms1);
        bed.Set("trigger-edge", value);
        bed.Set("trigger-mode", Oscilloscope.Normal);

        bed.Wave(20_000_000, 10_000_000, 3, ClockModuleShape);

        var max = bed.Columns("ch1-max");
        Assert.Equal(before, max[95], 0.01);
        Assert.Equal(after, max[105], 0.01);
    }

    [Fact]
    public void Each_edge_counts_whatever_the_time_base_and_is_measured_at_once()
    {
        var bed = new Bed();
        bed.Set("timebase", Ns100);

        bed.Wave(1000, 500, 5, ClockModuleShape);

        Assert.Equal((5.0, 1000.0, 200.0, 1.0), (bed.Read("ch1-rises"), bed.Read("ch1-period"), bed.Read("ch1-span"), bed.Read("ch1-grounded")));
    }

    [Theory]
    [InlineData(-1, NetValue.Strong0)]
    [InlineData(200, NetValue.Strong1)]
    public void A_probe_unplaced_or_with_its_ground_off_reads_0_V(double span, NetValue ground)
    {
        var bed = new Bed(span: span);
        bed.Bench.Drive(bed.Ground, ground);

        bed.Bench.Drive(bed.Tip, NetValue.Strong1);
        bed.Bench.Advance(60_000_000);
        bed.Bench.Advance(60_000_000);

        Assert.Equal(0, bed.Columns("ch1-max").Max(), 0.01);
        Assert.Equal(0, bed.Read("ch1-grounded"));
    }

    [Fact]
    public void A_ground_planted_far_from_the_tip_distorts_what_is_drawn()
    {
        double Highest(double span)
        {
            var bed = new Bed(span: span);
            bed.Set("timebase", Ns100);
            bed.Set("trigger-mode", Oscilloscope.Normal);
            bed.Bench.Advance(20_000_000);
            bed.Wave(20_000_000, 10_000_000, 1, Oscillator(0));
            return bed.Read("ch1-highest");
        }

        Assert.Equal(5, Highest(700), 0.01);
        Assert.True(Highest(3000) > 6);
    }

    [Fact]
    public void A_fast_time_base_shows_the_edges_in_their_columns()
    {
        var bed = new Bed();
        bed.Set("timebase", Us1);
        bed.Set("trigger-mode", Oscilloscope.Normal);
        bed.Bench.Advance(20_000_000);

        bed.Wave(2000, 1000, 8, ClockModuleShape);

        // 10 µs on screen, a column 20 ns: the crossing at column 100, high for 1 µs, low for the next.
        var (max, min) = (bed.Columns("ch1-max"), bed.Columns("ch1-min"));
        Assert.Equal((5.0, 5.0), (Math.Round(max[125], 2), Math.Round(min[125], 2)));
        Assert.Equal((0.0, 0.0), (Math.Round(max[175], 2), Math.Round(min[175], 2)));
        Assert.Equal((5.0, 5.0), (Math.Round(max[225], 2), Math.Round(min[225], 2)));
    }
}
