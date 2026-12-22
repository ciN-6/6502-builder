using RetroComputer.Modding;
using RetroComputer.Modding.Testing;

namespace RetroComputer.Mods.Core.Tests;

/// <summary>The LED and the 220 Ω resistor on the part test bench: lit from 1 mA of current, its brightness the current averaged.</summary>
public sealed class LedTests
{
    [Fact]
    public void It_is_a_two_lead_part_anode_first_with_a_brightness_channel_and_a_chip()
    {
        var data = Led.Data;

        Assert.Equal(("core.led", "core.part.led"), (data.Id, data.NameKey));
        Assert.Equal(new TwoLeadPackage(maxSpan: 4), data.Package);
        Assert.Equal(["A", "K"], data.Pins.Select(pin => pin.Name));
        Assert.All(data.Pins, pin => Assert.Equal(PinKind.Passive, pin.Kind));
        Assert.Equal([new VisualChannelData("brightness")], data.VisualChannels);
        Assert.Empty(data.Resistors);
        Assert.IsType<LedChip>(((IPartClass)new LedPart()).CreateChip());
    }

    [Fact]
    public void It_declares_a_one_way_element_with_a_2_V_threshold_and_10_ohms_inside_that_stands_30_mA()
    {
        var element = Assert.IsType<OneWayElementData>(Assert.Single(Led.Data.AnalogElements));
        Assert.Equal((Led.Anode, Led.Cathode, 2.0, 10.0), (element.Anode, element.Cathode, element.ThresholdVolts, element.Ohms));
        Assert.Equal((0.03, null), (element.MaxAmperes, element.NameKey));
    }

    [Theory]
    [InlineData(1, 0.001, true)]
    [InlineData(1, 0.0009999, false)]
    [InlineData(1, 0.0, false)]
    [InlineData(1, 0.013, true)]
    public void It_is_lit_from_1_mA_up(int _, double amperes, bool lit) => Assert.Equal(lit, Led.IsLit(amperes));

    [Fact]
    public void Its_brightness_follows_the_current_and_tops_out_at_10_mA()
    {
        Assert.Equal(0, Led.BrightnessAt(0.0005));
        Assert.Equal(0.3, Led.BrightnessAt(0.003), 9);
        Assert.Equal(1, Led.BrightnessAt(0.013));
        Assert.Equal(1, Led.BrightnessAt(1));
    }

    [Fact]
    public void Between_the_rails_through_220_ohms_about_13_mA_flow_and_it_is_lit()
    {
        var (bench, led, anode, cathode) = Placed();
        var (rail, resistor) = (bench.AddNet(), bench.Place(Resistor220.Data, chip: null));
        bench.Connect(resistor, 1, rail);
        bench.Connect(resistor, 2, anode);
        bench.Drive(rail, NetValue.Strong1);
        bench.Drive(cathode, NetValue.Strong0);

        Assert.InRange(bench.Current(led, 0), 0.0125, 0.0135);
        Assert.Equal(1, bench.Visual(led, "brightness"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_resistor_on_the_anode_side_or_the_cathode_side_gives_the_same_current(bool onAnode)
    {
        var bench = new PartTestBench(seed: 1);
        var (top, middle, bottom) = (bench.AddNet(), bench.AddNet(), bench.AddNet());
        var led = bench.Place(Led.Data, new LedChip());
        var resistor = bench.Place(Resistor220.Data, chip: null);
        var (ledAnode, ledCathode) = onAnode ? (middle, bottom) : (top, middle);
        bench.Connect(led, Led.Anode, ledAnode);
        bench.Connect(led, Led.Cathode, ledCathode);
        bench.Connect(resistor, 1, onAnode ? top : middle);
        bench.Connect(resistor, 2, onAnode ? middle : bottom);
        bench.Drive(top, NetValue.Strong1);
        bench.Drive(bottom, NetValue.Strong0);

        Assert.InRange(bench.Current(led, 0), 0.0125, 0.0135);
        Assert.Equal(1, bench.Visual(led, "brightness"));
    }

    [Fact]
    public void The_wrong_way_round_it_is_dark()
    {
        var (bench, led, anode, cathode) = Placed();
        bench.Drive(anode, NetValue.Strong0);
        bench.Drive(cathode, NetValue.Strong1);

        Assert.Equal(0, bench.Current(led, 0));
        Assert.Equal(0, bench.Visual(led, "brightness"));
    }

    [Fact]
    public void Under_1_mA_it_is_dark()
    {
        var (bench, led, anode, cathode) = Placed();
        var (rail, resistor) = (bench.AddNet(), bench.Place(ResistorOf(4700), chip: null));
        bench.Connect(resistor, 1, rail);
        bench.Connect(resistor, 2, anode);
        bench.Drive(rail, NetValue.Strong1);
        bench.Drive(cathode, NetValue.Strong0);

        // (5 V - 2 V) / 4.71 kΩ: about 0.64 mA.
        Assert.InRange(bench.Current(led, 0), 0.0005, 0.00099);
        Assert.Equal(0, bench.Visual(led, "brightness"));
    }

    [Fact]
    public void With_1k_it_is_visibly_less_bright_than_with_220()
    {
        double Brightness(PartData resistorData)
        {
            var bench = new PartTestBench(seed: 1);
            var (top, middle, bottom) = (bench.AddNet(), bench.AddNet(), bench.AddNet());
            var led = bench.Place(Led.Data, new LedChip());
            var resistor = bench.Place(resistorData, chip: null);
            bench.Connect(resistor, 1, top);
            bench.Connect(resistor, 2, middle);
            bench.Connect(led, Led.Anode, middle);
            bench.Connect(led, Led.Cathode, bottom);
            bench.Drive(top, NetValue.Strong1);
            bench.Drive(bottom, NetValue.Strong0);
            return bench.Visual(led, "brightness");
        }

        Assert.Equal(1, Brightness(Resistor220.Data));
        Assert.InRange(Brightness(Resistor.Data), 0.2, 0.4);
    }

    [Fact]
    public void A_powered_LED_with_a_floating_cathode_reads_3_V_there_with_no_current_and_stays_dark()
    {
        var (bench, led, anode, cathode) = Placed();
        bench.Drive(anode, NetValue.Strong1);

        Assert.Equal(NetValue.X, bench.Read(cathode));
        Assert.Equal(3, bench.Voltage(cathode), 6);
        Assert.Equal(0, bench.Current(led, 0));
        Assert.Equal(0, bench.Visual(led, "brightness"));
    }

    [Fact]
    public void Its_brightness_is_the_current_averaged_over_a_window()
    {
        var (bench, led, anode, cathode) = Placed();
        bench.Drive(cathode, NetValue.Strong0);
        var start = bench.VisualSum(led, "brightness");

        // Lit a quarter of each microsecond, for ten microseconds.
        for (var period = 0; period < 10; period++)
        {
            bench.Drive(anode, NetValue.Strong1);
            bench.Advance(250);
            bench.Drive(anode, NetValue.Strong0);
            bench.Advance(750);
        }

        Assert.Equal(0.25, (bench.VisualSum(led, "brightness") - start) / 10_000, 9);
        Assert.Equal(0, bench.Visual(led, "brightness"));
    }

    [Fact]
    public void Floating_it_stays_dark()
    {
        var (bench, led, _, _) = Placed();

        bench.Advance(1000);

        Assert.Equal(0, bench.Visual(led, "brightness"));
        Assert.Equal(0, bench.VisualSum(led, "brightness"));
    }

    [Fact]
    public void Its_dome_lies_across_its_leads_and_its_glow_grows_with_its_brightness()
    {
        var pins = new[] { new PaintPoint(0, 0), new PaintPoint(300, 0) };
        var dark = new RecordingPainter(pins: pins);
        Led.Data.Drawing!.Draw(dark);
        var dome = dark.Calls.OfType<EllipseCall>().First();
        Assert.Equal((new PaintPoint(150, 0), LedDrawing.Radius, LedDrawing.Dome), (dome.Centre, dome.RadiusX, dome.Fill!.Value));

        var off = new RecordingPainter(pins: pins, visuals: [0]);
        Led.Data.Drawing.DrawVisuals(off);
        Assert.Empty(off.Calls);

        var half = new RecordingPainter(pins: pins, visuals: [0.5]);
        var full = new RecordingPainter(pins: pins, visuals: [1]);
        Led.Data.Drawing.DrawVisuals(half);
        Led.Data.Drawing.DrawVisuals(full);
        Assert.NotEmpty(full.Calls);
        Assert.All(full.Calls.OfType<EllipseCall>(), glow => Assert.Equal(new PaintPoint(150, 0), glow.Centre));
        var core = full.Calls.OfType<EllipseCall>().Single(call => call.RadiusX == LedDrawing.Radius);
        Assert.Equal(LedDrawing.Glow, core.Fill!.Value);
        Assert.True(half.Calls.OfType<EllipseCall>().Single(call => call.RadiusX == LedDrawing.Radius).Fill!.Value.A < 0xFF);
    }

    [Fact]
    public void An_overloaded_LED_shines_too_bright_more_and_more_until_it_burns_out_and_goes_dark()
    {
        var pins = new[] { new PaintPoint(0, 0), new PaintPoint(300, 0) };
        RecordingPainter Drawn(double brightness, double overload, int[]? burnt = null)
        {
            var painter = new RecordingPainter(pins: pins, visuals: [brightness], overloads: [overload], burntElements: burnt);
            Led.Data.Drawing!.DrawVisuals(painter);
            return painter;
        }

        double Reach(RecordingPainter painter) => painter.Calls.OfType<EllipseCall>().Max(call => call.RadiusX);
        byte Core(RecordingPainter painter) => painter.Calls.OfType<EllipseCall>().Single(call => call.RadiusX == LedDrawing.Radius).Fill!.Value.G;

        var normal = Drawn(1, 0);
        var warm = Drawn(1, 0.3);
        var hot = Drawn(1, 0.9);

        Assert.True(Reach(warm) > Reach(normal));
        Assert.True(Reach(hot) > Reach(warm));
        // The core goes from red toward white.
        Assert.True(Core(hot) > Core(warm) && Core(warm) > Core(normal));
        // Burnt out, it is open: no current, no brightness, nothing drawn.
        Assert.Empty(Drawn(0, 1, burnt: [0]).Calls);
    }

    [Fact]
    public void The_220_resistor_is_the_1k_s_twin_with_red_red_brown_bands()
    {
        var data = Resistor220.Data;

        Assert.Equal(("core.resistor-220", "core.part.resistor-220"), (data.Id, data.NameKey));
        Assert.Equal(Resistor.Data.Package, data.Package);
        Assert.Equal(Resistor.Data.Pins, data.Pins);
        Assert.Equal(new ResistorData(1, 2, 220) { MaxWatts = 0.25 }, Assert.Single(data.Resistors));
        Assert.Null(((IPartClass)new Resistor220Part()).CreateChip());
        Assert.Same(data.Drawing, ((IPartClass)new Resistor220Part()).Drawing);
        Assert.Equal(ResistorDrawing.BandsOf(220), Assert.IsType<ResistorDrawing>(data.Drawing).Bands);
    }

    private static PartData ResistorOf(double ohms) =>
        new("test.resistor", "test.part.resistor", Resistor.Data.Pins, Resistor.Data.Package, new Money(1), resistors: [new ResistorData(1, 2, ohms)]);

    private static (PartTestBench Bench, BenchPart Led, BenchNet Anode, BenchNet Cathode) Placed()
    {
        var bench = new PartTestBench(seed: 1);
        var (anode, cathode) = (bench.AddNet(), bench.AddNet());
        var led = bench.Place(Led.Data, new LedChip());
        bench.Connect(led, Led.Anode, anode);
        bench.Connect(led, Led.Cathode, cathode);
        return (bench, led, anode, cathode);
    }
}
