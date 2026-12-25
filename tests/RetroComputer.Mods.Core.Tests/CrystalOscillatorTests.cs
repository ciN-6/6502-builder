using RetroComputer.Modding;
using RetroComputer.Modding.Testing;

namespace RetroComputer.Mods.Core.Tests;

/// <summary>The 1 MHz crystal oscillator on the part test bench: a clock as long as it is powered, nothing to set.</summary>
public sealed class CrystalOscillatorTests
{
    [Fact]
    public void It_is_a_DIP_14_with_only_its_four_corner_legs_at_2_50_with_one_grade_and_nothing_to_set()
    {
        var data = CrystalOscillator.Data;

        Assert.Equal("core.crystal-oscillator-1mhz", data.Id);
        Assert.Equal("core.part.crystal-oscillator-1mhz", data.NameKey);
        Assert.Equal(new DipPackage(14, DipWidth.Narrow) { Legs = [1, 7, 8, 14] }, data.Package);
        Assert.Equal(new Money(250), data.Price);
        Assert.True(data.HasImplicitGrade);
        Assert.False(data.IsEquipment);
        Assert.Empty(data.Controls);
        Assert.Equal(
            [(1, "NC", PinKind.NotConnected), (7, "GND", PinKind.Ground), (8, "OUT", PinKind.PushPull), (14, "VCC", PinKind.Power)],
            data.Pins.Where(pin => data.HasLeg(pin.Number)).Select(pin => (pin.Number, pin.Name, pin.Kind)));
    }

    [Fact]
    public void Its_pinout_shows_its_four_legs_and_no_leg_it_lacks_can_be_highlighted()
    {
        Func<string, PartData?> find = _ => CrystalOscillator.Data;
        var painter = new RecordingPainter();

        new PinoutFigureKind().Read(CrystalOscillator.Data.Id, find).Draw(painter);

        Assert.Equal(["1", "NC", "7", "GND", "8", "OUT", "14", "VCC"], painter.Calls.OfType<TextCall>().Select(call => call.Text.Text));
        Assert.Throws<ArgumentException>(() => new PinoutFigureKind().Read($"{CrystalOscillator.Data.Id} highlight=2", find));
    }

    [Fact]
    public void The_bench_has_no_leg_to_wire_where_the_can_has_none()
    {
        var bench = new PartTestBench(seed: 1);
        var part = bench.Place(CrystalOscillator.Data, new CrystalOscillator());

        Assert.Throws<ArgumentException>(() => bench.Connect(part, 2, bench.AddNet()));
    }

    [Fact]
    public void The_clock_module_s_output_has_edges_of_100_ns_and_the_other_parts_say_nothing_of_theirs()
    {
        Assert.Equal(100, ClockModule.Data.Pins[ClockModule.Clk - 1].EdgeNanoseconds);
        Assert.Equal(0, Hc00.Data.Pins[2].EdgeNanoseconds);
    }

    [Fact]
    public void Its_output_has_edges_of_3_ns_behind_70_ohms()
    {
        var output = CrystalOscillator.Data.Pins[CrystalOscillator.Output - 1];

        Assert.Equal((3, 70), (output.EdgeNanoseconds, output.OutputOhms));
    }

    [Fact]
    public void Powered_it_gives_exactly_1_MHz_in_simulated_time()
    {
        var oscillator = new Oscillator();
        oscillator.Power();

        // A half period low, a half period high, to the nanosecond, a thousand periods on.
        for (var period = 0; period < 1000; period++)
        {
            Assert.Equal(NetValue.Strong0, oscillator.ReadAfter(1));
            Assert.Equal(NetValue.Strong0, oscillator.ReadAfter(498));
            Assert.Equal(NetValue.Strong1, oscillator.ReadAfter(1));
            Assert.Equal(NetValue.Strong1, oscillator.ReadAfter(499));
            Assert.Equal(NetValue.Strong0, oscillator.ReadAfter(1));
        }

        Assert.Equal(1_000_000, oscillator.Bench.Now);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void Without_its_ground_or_its_supply_it_gives_no_clock(bool vcc, bool gnd)
    {
        var oscillator = new Oscillator();
        oscillator.Power(vcc, gnd);

        for (var step = 0; step < 8; step++)
            Assert.Equal(NetValue.Z, oscillator.ReadAfter(250));
    }

    [Fact]
    public void Its_supply_back_it_ticks_again_at_1_MHz()
    {
        var oscillator = new Oscillator();
        oscillator.Power();
        oscillator.Bench.Advance(1700);
        oscillator.Power(vcc: false);
        oscillator.Bench.Advance(100);

        oscillator.Power();

        Assert.Equal(NetValue.Strong0, oscillator.ReadAfter(499));
        Assert.Equal(NetValue.Strong1, oscillator.ReadAfter(1));
        Assert.Equal(NetValue.Strong0, oscillator.ReadAfter(500));
    }

    private sealed class Oscillator
    {
        private readonly BenchNet _output, _vcc, _gnd;

        public Oscillator()
        {
            var part = Bench.Place(CrystalOscillator.Data, new CrystalOscillator());
            _output = Wire(CrystalOscillator.Output);
            _vcc = Wire(CrystalOscillator.Vcc);
            _gnd = Wire(CrystalOscillator.Gnd);

            BenchNet Wire(int pin)
            {
                var net = Bench.AddNet();
                Bench.Connect(part, pin, net);
                return net;
            }
        }

        public PartTestBench Bench { get; } = new(seed: 1, modelsSupplies: true);

        public void Power(bool vcc = true, bool gnd = true)
        {
            Bench.Drive(_vcc, vcc ? NetValue.Strong1 : NetValue.Z);
            Bench.Drive(_gnd, gnd ? NetValue.Strong0 : NetValue.Z);
        }

        public NetValue ReadAfter(long nanoseconds)
        {
            Bench.Advance(nanoseconds);
            return Bench.Read(_output);
        }
    }
}
