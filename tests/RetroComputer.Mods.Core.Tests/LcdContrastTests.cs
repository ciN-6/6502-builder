using RetroComputer.Modding;
using RetroComputer.Modding.Testing;

namespace RetroComputer.Mods.Core.Tests;

/// <summary>
/// The contrast of the 8×1 LCD: V0 tied to VDD by an internal ladder of 11 kΩ, <c>VDD − V0</c> in the reading, what the
/// screen makes of it, and the readable range of a potentiometer wired to it.
/// </summary>
public sealed class LcdContrastTests
{
    private const double Millivolt = 0.001;

    private sealed class Rig
    {
        public Rig()
        {
            Bench = new PartTestBench(seed: 1, modelsSupplies: true);
            Lcd = Bench.Place(Lcd8x1.Data, new Lcd8x1());
            Ground = Bench.AddNet();
            Supply = Bench.AddNet();
            V0 = Bench.AddNet();
            Bench.Connect(Lcd, St7066U.Vss, Ground);
            Bench.Connect(Lcd, St7066U.Vdd, Supply);
            Bench.Connect(Lcd, St7066U.V0, V0);
            Bench.Drive(Ground, NetValue.Strong0);
            Bench.Drive(Supply, NetValue.Strong1);
            Bench.Advance(1_000_000);
        }

        public PartTestBench Bench { get; }
        public BenchPart Lcd { get; }
        public BenchNet Ground { get; }
        public BenchNet Supply { get; }
        public BenchNet V0 { get; }

        public double Contrast => Bench.Reading(Lcd)[Lcd8x1.Reading.Offset("contrast")];

        /// <summary>A potentiometer on the rig: its end 1 on the ground, its wiper on V0, its end 3 left alone or on the supply.</summary>
        public BenchPart AddPotentiometer(bool threeWires)
        {
            var pot = Bench.Place(Potentiometer.Data, null);
            var end3 = threeWires ? Supply : Bench.AddNet();
            Bench.Connect(pot, Potentiometer.EndA, Ground);
            Bench.Connect(pot, Potentiometer.Wiper, V0);
            Bench.Connect(pot, Potentiometer.EndB, end3);
            return pot;
        }
    }

    [Fact]
    public void V0_is_an_analog_pin_tied_to_VDD_by_a_ladder_of_11_kilohms_inside_the_module()
    {
        var data = Lcd8x1.Data;

        Assert.Equal(PinKind.Analog, data.Pins[St7066U.V0 - 1].Kind);
        var ladder = Assert.IsType<SourceElementData>(Assert.Single(data.AnalogElements));
        Assert.Equal((St7066U.V0, 5.0), (ladder.Pin, ladder.Volts));
        Assert.Equal(11_000, 1 / ladder.Siemens, 1e-6);
    }

    [Fact]
    public void With_V0_in_the_air_the_contrast_is_nil_and_the_screen_is_blank()
    {
        var rig = new Rig();

        Assert.Equal(0, rig.Contrast, Millivolt);
        Assert.Equal(0, LcdContrast.Lit(rig.Contrast));
    }

    [Fact]
    public void With_V0_on_the_ground_the_contrast_is_the_whole_supply_and_the_screen_too_dark()
    {
        var rig = new Rig();
        rig.Bench.Drive(rig.V0, NetValue.Strong0);

        Assert.Equal(5, rig.Contrast, Millivolt);
    }

    [Fact]
    public void With_V0_on_VDD_the_contrast_is_nil()
    {
        var rig = new Rig();
        var wire = rig.Bench.AddNet();
        var pot = rig.Bench.Place(Potentiometer.Data, null);
        rig.Bench.Connect(pot, Potentiometer.EndA, rig.Supply);
        rig.Bench.Connect(pot, Potentiometer.Wiper, rig.V0);
        rig.Bench.Connect(pot, Potentiometer.EndB, wire);
        rig.Bench.SetControl(pot, "angle", 0);

        Assert.Equal(0, rig.Contrast, Millivolt);
    }

    [Fact]
    public void Turning_the_knob_changes_the_contrast_at_once_with_no_program_running()
    {
        var rig = new Rig();
        var pot = rig.AddPotentiometer(threeWires: false);

        rig.Bench.SetControl(pot, "angle", 0);
        var atFirstStop = rig.Contrast;
        rig.Bench.SetControl(pot, "angle", 280);
        var atLastStop = rig.Contrast;

        Assert.Equal(5, atFirstStop, Millivolt);
        Assert.Equal(55.0 / 21, atLastStop, Millivolt);
    }

    [Theory]
    [InlineData(false, 28, 58)]
    [InlineData(true, 13, 26)]
    public void The_readable_range_of_a_potentiometer_is_about_31_degrees_on_two_wires_and_14_on_three(bool threeWires, int first, int last)
    {
        var rig = new Rig();
        var pot = rig.AddPotentiometer(threeWires);

        var readable = new List<int>();
        for (var angle = 0; angle <= Potentiometer.MaxAngle; angle++)
        {
            rig.Bench.SetControl(pot, "angle", angle);
            if (rig.Contrast is >= LcdContrast.PaleVolts - Millivolt and <= LcdContrast.GhostVolts + Millivolt)
                readable.Add(angle);
        }

        Assert.Equal(readable.Count, readable[^1] - readable[0] + 1);
        Assert.InRange(readable[0], first - 1, first + 1);
        Assert.InRange(readable[^1], last - 1, last + 1);
        Assert.InRange(readable.Count, threeWires ? 13 : 30, threeWires ? 15 : 33);
    }

    [Theory]
    [InlineData(3.0, 0, 0)]
    [InlineData(3.8, 0, 0)]
    [InlineData(4.0, 0.4, 0)]
    [InlineData(4.2, 0.8, 0)]
    [InlineData(4.3, 0.9, 0)]
    [InlineData(4.4, 1, 0)]
    [InlineData(4.5, 1, 0.05)]
    [InlineData(4.6, 1, 0.1)]
    [InlineData(4.8, 1, 0.475)]
    [InlineData(5.0, 1, 0.85)]
    public void The_screen_fades_continuously_between_the_marks_of_the_data_sheet(double volts, double lit, double unlit)
    {
        Assert.Equal(lit, LcdContrast.Lit(volts), 1e-9);
        Assert.Equal(unlit, LcdContrast.Unlit(volts), 1e-9);
    }

    [Fact]
    public void The_screen_never_gets_lighter_as_the_contrast_grows()
    {
        var (lit, unlit) = (0.0, 0.0);
        for (var volts = 3.0; volts <= 5.0; volts += 0.01)
        {
            Assert.True(LcdContrast.Lit(volts) >= lit - 1e-12);
            Assert.True(LcdContrast.Unlit(volts) >= unlit - 1e-12);
            (lit, unlit) = (LcdContrast.Lit(volts), LcdContrast.Unlit(volts));
        }
    }
}
