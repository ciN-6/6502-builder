using RetroComputer.Modding;
using RetroComputer.Modding.Testing;

namespace RetroComputer.Mods.Core.Tests;

/// <summary>The 10 kΩ potentiometer on the part test bench: the resistance from the wiper to each end follows the knob's angle.</summary>
public sealed class PotentiometerTests
{
    private const double OneMillivolt = 0.001;

    /// <summary>A pot with its end 1 at 0 V, its end 3 at 5 V and its wiper on a net of its own.</summary>
    private static (PartTestBench Bench, BenchPart Pot, BenchNet Wiper) Divider()
    {
        var bench = new PartTestBench(seed: 1);
        var (low, wiper, high) = (bench.AddNet(), bench.AddNet(), bench.AddNet());
        var pot = bench.Place(Potentiometer.Data, null);
        bench.Connect(pot, 1, low);
        bench.Connect(pot, 2, wiper);
        bench.Connect(pot, 3, high);
        bench.Drive(low, NetValue.Strong0);
        bench.Drive(high, NetValue.Strong1);
        return (bench, pot, wiper);
    }

    /// <summary>A 1 kΩ resistor to load the wiper.</summary>
    private static readonly PartData LoadData = Resistor.Data;

    [Fact]
    public void The_pot_is_a_10k_trimmer_of_three_pins_with_one_knob_that_starts_halfway()
    {
        var data = Potentiometer.Data;

        Assert.Equal(new Money(250), data.Price);
        Assert.Equal(["1", "2", "3"], data.Pins.Select(pin => pin.Name));
        Assert.Single(data.Grades);
        var knob = Assert.Single(data.Controls);
        Assert.Equal((ControlKind.Knob, 281, 140), (knob.Kind, knob.ValueCount, knob.InitialValue));
    }

    [Fact]
    public void Its_pins_stand_on_the_pin_pitch_with_the_wiper_one_row_off_the_two_ends()
    {
        var offsets = PinLayout.Offsets(Potentiometer.Data);

        Assert.Equal(new PaintPoint(0, 0), offsets[0]);
        Assert.Equal(200, offsets[2].X - offsets[0].X);
        Assert.Equal(offsets[0].Y, offsets[2].Y);
        Assert.Equal(Package.PinPitchMils, Math.Abs(offsets[1].Y - offsets[0].Y));
        Assert.Equal(375, Potentiometer.BodyBounds.Width);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(70)]
    [InlineData(140)]
    [InlineData(210)]
    [InlineData(279)]
    [InlineData(280)]
    public void The_resistance_from_the_wiper_to_each_end_follows_the_angle(int angle)
    {
        var (bench, pot, wiper) = Divider();
        bench.SetControl(pot, "angle", angle);

        // Hold the wiper at 2.5 V: each half then carries the current its resistance lets through.
        bench.Drive(wiper, NetValue.X);
        var fromEnd1 = 2.5 / Math.Abs(bench.Current(pot, 0));
        var toEnd3 = 2.5 / Math.Abs(bench.Current(pot, 1));

        var expected = Potentiometer.Ohms * angle / Potentiometer.MaxAngle;
        Assert.Equal(Math.Max(VariableResistorData.MinOhms, expected), fromEnd1, 0.01);
        Assert.Equal(Math.Max(VariableResistorData.MinOhms, Potentiometer.Ohms - expected), toEnd3, 0.01);
    }

    [Fact]
    public void At_the_stops_the_wiper_is_on_an_end_and_the_other_half_has_the_whole_resistance()
    {
        var (bench, pot, wiper) = Divider();
        bench.Drive(wiper, NetValue.X);

        bench.SetControl(pot, "angle", 0);
        Assert.InRange(2.5 / Math.Abs(bench.Current(pot, 0)), 0, 0.01);
        Assert.Equal(Potentiometer.Ohms, 2.5 / Math.Abs(bench.Current(pot, 1)), 0.01);

        bench.SetControl(pot, "angle", 280);
        Assert.Equal(Potentiometer.Ohms, 2.5 / Math.Abs(bench.Current(pot, 0)), 0.01);
        Assert.InRange(2.5 / Math.Abs(bench.Current(pot, 1)), 0, 0.01);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(70, 1.25)]
    [InlineData(140, 2.5)]
    [InlineData(210, 3.75)]
    [InlineData(280, 5)]
    public void Between_its_ends_the_wiper_s_voltage_follows_the_angle(int angle, double volts)
    {
        var (bench, pot, wiper) = Divider();

        bench.SetControl(pot, "angle", angle);

        Assert.Equal(volts, bench.Voltage(wiper), OneMillivolt);
    }

    [Fact]
    public void At_the_first_stop_the_wiper_is_at_pin_1_and_at_the_last_stop_at_pin_3()
    {
        var (bench, pot, wiper) = Divider();

        bench.SetControl(pot, "angle", 0);
        Assert.Equal(0, bench.Voltage(wiper), OneMillivolt);
        Assert.Equal(NetValue.Weak0, bench.Read(wiper));

        bench.SetControl(pot, "angle", 280);
        Assert.Equal(5, bench.Voltage(wiper), OneMillivolt);
        Assert.Equal(NetValue.Weak1, bench.Read(wiper));
    }

    [Fact]
    public void It_starts_halfway_and_turning_it_back_to_where_it_was_gives_the_same_voltage()
    {
        var (bench, pot, wiper) = Divider();
        Assert.Equal(140, bench.ControlValue(pot, "angle"));
        Assert.Equal(2.5, bench.Voltage(wiper), OneMillivolt);

        bench.SetControl(pot, "angle", 250);
        bench.SetControl(pot, "angle", 140);

        Assert.Equal(2.5, bench.Voltage(wiper), OneMillivolt);
    }

    [Fact]
    public void A_load_on_the_wiper_pulls_its_voltage_down_and_a_knob_turned_under_it_moves_it_at_once()
    {
        var (bench, pot, wiper) = Divider();
        var load = bench.Place(LoadData, null);
        bench.Connect(load, 1, wiper);
        var ground = bench.AddNet();
        bench.Connect(load, 2, ground);
        bench.Drive(ground, NetValue.Strong0);

        // 10 kΩ halfway: 5 kΩ above the wiper, and 5 kΩ in parallel with the 1 kΩ load below.
        var halfway = 5 * (5000 * 1000 / 6000.0) / (5000 + 5000 * 1000 / 6000.0);
        Assert.Equal(halfway, bench.Voltage(wiper), OneMillivolt);

        bench.SetControl(pot, "angle", 280);
        Assert.Equal(5, bench.Voltage(wiper), OneMillivolt);
    }

    [Fact]
    public void The_knob_takes_only_the_angles_between_its_stops()
    {
        var (bench, pot, _) = Divider();

        Assert.Throws<ArgumentOutOfRangeException>(() => bench.SetControl(pot, "angle", 281));
        Assert.Throws<ArgumentOutOfRangeException>(() => bench.SetControl(pot, "angle", -1));
    }

    /// <summary>Where the index dot of the knob lies, at an angle.</summary>
    private static PaintPoint Index(int angle)
    {
        var painter = new RecordingPainter(controls: [angle]);
        Potentiometer.Data.Drawing!.Draw(painter);
        return painter.Calls.OfType<EllipseCall>().Last().Centre;
    }

    [Fact]
    public void The_index_of_the_knob_points_straight_up_halfway_and_140_degrees_to_each_side_at_the_stops()
    {
        var centre = Potentiometer.KnobBounds.Centre;

        var halfway = Index(140);
        Assert.Equal(centre.X, halfway.X, 1e-6);
        Assert.True(halfway.Y < centre.Y);

        var (first, last) = (Index(0), Index(280));
        Assert.True(first.X < centre.X && last.X > centre.X);
        Assert.Equal(centre.X - first.X, last.X - centre.X, 1e-6);
        // 140 degrees from straight up: past the horizontal, so below the centre.
        Assert.True(first.Y > centre.Y && last.Y > centre.Y);
        Assert.Equal(Math.Sin(140 * Math.PI / 180), (last.X - centre.X) / Math.Sqrt(Math.Pow(last.X - centre.X, 2) + Math.Pow(last.Y - centre.Y, 2)), 1e-9);
    }

    [Fact]
    public void The_knob_is_drawn_halfway_while_the_part_has_no_control_values_yet()
    {
        var painter = new RecordingPainter();

        Potentiometer.Data.Drawing!.Draw(painter);

        var slot = painter.Calls.OfType<LineCall>().Single();
        Assert.Equal(slot.From.X, slot.To.X, 1e-6);
        Assert.Equal(Potentiometer.KnobBounds.Centre.X, painter.Calls.OfType<EllipseCall>().Last().Centre.X, 1e-6);
    }
}
