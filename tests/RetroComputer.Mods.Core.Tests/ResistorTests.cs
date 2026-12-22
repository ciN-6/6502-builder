using RetroComputer.Modding;
using RetroComputer.Modding.Testing;

namespace RetroComputer.Mods.Core.Tests;

/// <summary>The 1 kΩ resistor on the part test bench: a weak level through it, never one of its own.</summary>
public sealed class ResistorTests
{
    [Fact]
    public void It_is_a_two_lead_part_with_no_chip_reaching_one_to_six_holes()
    {
        var data = Resistor.Data;

        Assert.Equal(("core.resistor-1k", "core.part.resistor-1k"), (data.Id, data.NameKey));
        Assert.Equal(new TwoLeadPackage(maxSpan: 6), data.Package);
        Assert.All(data.Pins, pin => Assert.Equal(PinKind.Passive, pin.Kind));
        Assert.Equal(new ResistorData(1, 2, 1000) { MaxWatts = 0.25 }, Assert.Single(data.Resistors));
        Assert.Null(((IPartClass)new ResistorPart()).CreateChip());
    }

    [Fact]
    public void A_pull_up_gives_a_weak_1_to_a_pin_nothing_else_drives()
    {
        var (bench, supply, pin) = PullUp();

        bench.Drive(supply, NetValue.Strong1);

        Assert.Equal(NetValue.Weak1, bench.Read(pin));
        Assert.Equal(NetValue.Strong1, bench.Read(supply));
    }

    [Fact]
    public void A_strong_driver_at_the_other_end_wins_and_the_supply_keeps_its_level()
    {
        var (bench, supply, pin) = PullUp();
        bench.Drive(supply, NetValue.Strong1);

        bench.Drive(pin, NetValue.Strong0);
        Assert.Equal((NetValue.Strong1, NetValue.Strong0), (bench.Read(supply), bench.Read(pin)));

        bench.Drive(pin, NetValue.Z);
        Assert.Equal(NetValue.Weak1, bench.Read(pin));
    }

    [Fact]
    public void Two_resistors_in_series_carry_a_weak_level_without_making_it_strong()
    {
        var bench = new PartTestBench(seed: 1);
        var (supply, middle, end) = (bench.AddNet(), bench.AddNet(), bench.AddNet());
        Wire(bench, supply, middle);
        Wire(bench, middle, end);

        bench.Drive(supply, NetValue.Strong0);

        Assert.Equal((NetValue.Weak0, NetValue.Weak0), (bench.Read(middle), bench.Read(end)));
    }

    [Fact]
    public void Resistors_never_keep_a_level_up_by_themselves_nor_oscillate()
    {
        // Two in parallel, then a third closing a loop: once the supply lets go, every net floats again.
        var bench = new PartTestBench(seed: 1);
        var (supply, pin, other) = (bench.AddNet(), bench.AddNet(), bench.AddNet());
        Wire(bench, supply, pin);
        Wire(bench, supply, pin);
        Wire(bench, pin, other);
        Wire(bench, other, supply);
        var listener = new Listener();
        var reader = bench.Place(new PartData("test.reader", "test.part.reader", [new(1, "IN", PinKind.Input)], new ModulePackage(1), new Money(1)), listener);
        bench.Connect(reader, 1, other);

        bench.Drive(supply, NetValue.Strong1);
        Assert.Equal((NetValue.Weak1, NetValue.Weak1), (bench.Read(pin), bench.Read(other)));

        bench.Drive(supply, NetValue.Z);
        Assert.Equal([NetValue.Z, NetValue.Z, NetValue.Z], new[] { supply, pin, other }.Select(bench.Read));
        Assert.InRange(listener.Calls, 1, 4);
    }

    [Fact]
    public void Its_bands_read_brown_black_red_gold_from_its_first_lead()
    {
        var painter = new RecordingPainter(pins: [new PaintPoint(0, 0), new PaintPoint(500, 0)]);

        Resistor.Data.Drawing!.Draw(painter);

        var bands = painter.Calls.OfType<PathCall>().ToList();
        Assert.Equal(
            [ResistorDrawing.DigitColours[1], ResistorDrawing.DigitColours[0], ResistorDrawing.DigitColours[2], ResistorDrawing.Gold],
            bands.Select(band => band.Fill!.Value));
        Assert.Equal(bands.OrderBy(band => band.Path.Segments.OfType<MoveTo>().Single().To.X), bands);
        Assert.Equal(
            [ResistorDrawing.DigitColours[2], ResistorDrawing.DigitColours[2], ResistorDrawing.DigitColours[1], ResistorDrawing.Gold],
            ResistorDrawing.BandsOf(220));
    }

    [Fact]
    public void The_15_ohm_resistor_is_the_1k_s_twin_with_brown_green_black_bands_and_stands_129_mA()
    {
        var data = Resistor15.Data;

        Assert.Equal(("core.resistor-15", "core.part.resistor-15", new Money(10)), (data.Id, data.NameKey, data.Price));
        Assert.Equal(Resistor.Data.Package, data.Package);
        Assert.Equal(Resistor.Data.Pins, data.Pins);
        Assert.Equal(new ResistorData(1, 2, 15) { MaxWatts = 0.25 }, Assert.Single(data.Resistors));
        Assert.Equal(0.1291, data.MaxAmperes(0)!.Value, 4);
        Assert.Same(data.Drawing, ((IPartClass)new Resistor15Part()).Drawing);
        Assert.Equal(
            [ResistorDrawing.DigitColours[1], ResistorDrawing.DigitColours[5], ResistorDrawing.DigitColours[0], ResistorDrawing.Gold],
            Assert.IsType<ResistorDrawing>(data.Drawing).Bands);
    }

    private static (PartTestBench Bench, BenchNet Supply, BenchNet Pin) PullUp()
    {
        var bench = new PartTestBench(seed: 1);
        var (supply, pin) = (bench.AddNet(), bench.AddNet());
        Wire(bench, supply, pin);
        return (bench, supply, pin);
    }

    private static void Wire(PartTestBench bench, BenchNet first, BenchNet second)
    {
        var resistor = bench.Place(Resistor.Data, chip: null);
        bench.Connect(resistor, 1, first);
        bench.Connect(resistor, 2, second);
    }

    private sealed class Listener : IChip
    {
        public int Calls { get; private set; }

        public void OnInputsChanged(IChipContext context) => Calls++;

        public void OnScheduledEvent(IChipContext context, int eventId) { }
    }
}
