using RetroComputer.Modding;
using RetroComputer.Modding.Testing;

namespace RetroComputer.Mods.Core.Tests;

/// <summary>The LED and the 220 Ω resistor on the part test bench: lit only anode at 1 and cathode at 0, its brightness averaged.</summary>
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

    [Theory]
    [InlineData(NetValue.Strong1, NetValue.Strong0, true)]
    [InlineData(NetValue.Weak1, NetValue.Weak0, true)]
    [InlineData(NetValue.Strong1, NetValue.Weak0, true)]
    [InlineData(NetValue.Strong0, NetValue.Strong1, false)]
    [InlineData(NetValue.Strong1, NetValue.Strong1, false)]
    [InlineData(NetValue.Strong0, NetValue.Strong0, false)]
    [InlineData(NetValue.Strong1, NetValue.Z, false)]
    [InlineData(NetValue.Z, NetValue.Strong0, false)]
    [InlineData(NetValue.X, NetValue.Strong0, false)]
    public void It_is_lit_only_while_its_anode_is_at_1_and_its_cathode_at_0_whatever_their_strength(NetValue anode, NetValue cathode, bool lit)
    {
        var (bench, led, anodeNet, cathodeNet) = Placed();

        bench.Drive(anodeNet, anode);
        bench.Drive(cathodeNet, cathode);

        Assert.Equal(lit, Led.IsLit(anode, cathode));
        Assert.Equal(lit ? 1 : 0, bench.Visual(led, "brightness"));
        // It drives neither of its nets.
        Assert.Equal((anode, cathode), (bench.Read(anodeNet), bench.Read(cathodeNet)));
    }

    [Fact]
    public void Through_a_220_resistor_to_ground_its_cathode_is_a_weak_0_and_it_lights_from_a_strong_1()
    {
        var (bench, led, anode, cathode) = Placed();
        var ground = bench.AddNet();
        var resistor = bench.Place(Resistor220.Data, chip: null);
        bench.Connect(resistor, 1, cathode);
        bench.Connect(resistor, 2, ground);
        bench.Drive(ground, NetValue.Strong0);

        bench.Drive(anode, NetValue.Strong1);

        Assert.Equal(NetValue.Weak0, bench.Read(cathode));
        Assert.Equal(1, bench.Visual(led, "brightness"));
    }

    [Fact]
    public void Its_brightness_is_the_fraction_of_time_it_was_lit_over_a_window()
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
    public void The_220_resistor_is_the_1k_s_twin_with_red_red_brown_bands()
    {
        var data = Resistor220.Data;

        Assert.Equal(("core.resistor-220", "core.part.resistor-220"), (data.Id, data.NameKey));
        Assert.Equal(Resistor.Data.Package, data.Package);
        Assert.Equal(Resistor.Data.Pins, data.Pins);
        Assert.Equal(new ResistorData(1, 2, 220), Assert.Single(data.Resistors));
        Assert.Null(((IPartClass)new Resistor220Part()).CreateChip());
        Assert.Same(data.Drawing, ((IPartClass)new Resistor220Part()).Drawing);
        Assert.Equal(ResistorDrawing.BandsOf(220), Assert.IsType<ResistorDrawing>(data.Drawing).Bands);
    }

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
