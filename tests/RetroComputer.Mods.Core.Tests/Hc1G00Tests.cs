using RetroComputer.Modding;
using RetroComputer.Modding.Testing;

namespace RetroComputer.Mods.Core.Tests;

/// <summary>The 74HC1G00 on the part test bench: one two-input NAND gate, strong output, released without power.</summary>
public sealed class Hc1G00Tests
{
    [Fact]
    public void The_74HC1G00_is_a_narrow_6_pin_DIP_adapter()
    {
        var data = Hc1G00.Data;

        Assert.Equal("core.74hc1g00", data.Id);
        Assert.Equal("core.part.74hc1g00", data.NameKey);
        Assert.Equal(new DipPackage(6, DipWidth.Narrow), data.Package);
        Assert.Equal(new Money(25), data.Price);
        Assert.Equal(["B", "A", "GND", "Y", "NC", "VCC"], data.Pins.Select(pin => pin.Name));
        Assert.Equal(
            [PinKind.Input, PinKind.Input, PinKind.Ground, PinKind.PushPull, PinKind.NotConnected, PinKind.Power],
            data.Pins.Select(pin => pin.Kind));
    }

    [Theory]
    [InlineData(false, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    public void The_gate_follows_the_NAND_truth_table(bool a, bool b, bool y)
    {
        var chip = new Chip();

        chip.Bench.Drive(chip.A, Strong(a));
        chip.Bench.Drive(chip.B, Strong(b));

        Assert.Equal(Strong(y), chip.Bench.Read(chip.Y));
    }

    [Fact]
    public void A_gate_with_both_inputs_tied_together_is_an_inverter_at_once()
    {
        var bench = new PartTestBench(seed: 1);
        var part = bench.Place(Hc1G00.Data, new Hc1G00());
        var (a15, ce) = (bench.AddNet(), bench.AddNet());
        bench.Connect(part, Hc1G00.InputA, a15);
        bench.Connect(part, Hc1G00.InputB, a15);
        bench.Connect(part, Hc1G00.Output, ce);

        bench.Drive(a15, NetValue.Strong1);
        Assert.Equal(NetValue.Strong0, bench.Read(ce));
        Assert.Equal(0, bench.Now);

        bench.Drive(a15, NetValue.Strong0);
        Assert.Equal(NetValue.Strong1, bench.Read(ce));
    }

    [Fact]
    public void An_input_at_no_level_gives_no_level_unless_the_other_input_is_low()
    {
        var chip = new Chip();

        chip.Bench.Drive(chip.B, NetValue.Strong1);
        Assert.Equal(NetValue.X, chip.Bench.Read(chip.Y));

        chip.Bench.Drive(chip.B, NetValue.Strong0);
        Assert.Equal(NetValue.Strong1, chip.Bench.Read(chip.Y));
    }

    [Fact]
    public void Without_power_its_output_is_released_and_with_it_back_it_drives_again()
    {
        var chip = new Chip(modelsSupplies: true);
        chip.Bench.Drive(chip.A, NetValue.Strong0);
        chip.Bench.Drive(chip.B, NetValue.Strong1);

        Assert.False(chip.Bench.IsPowered(chip.Part));
        Assert.Equal(NetValue.Z, chip.Bench.Read(chip.Y));

        chip.Bench.Drive(chip.Vcc, NetValue.Strong1);
        chip.Bench.Drive(chip.Gnd, NetValue.Strong0);
        Assert.True(chip.Bench.IsPowered(chip.Part));
        Assert.Equal(NetValue.Strong1, chip.Bench.Read(chip.Y));

        chip.Bench.Drive(chip.Vcc, NetValue.Strong0);
        Assert.Equal(NetValue.Z, chip.Bench.Read(chip.Y));
    }

    [Fact]
    public void Its_silkscreen_reads_1G00_untranslated()
    {
        Assert.Same(Hc1G00.Data.Drawing, new Hc1G00Part().Drawing);
        Assert.Equal("1G00", Hc1G00Drawing.Marking);
    }

    private static NetValue Strong(bool high) => high ? NetValue.Strong1 : NetValue.Strong0;

    private sealed class Chip
    {
        public Chip(bool modelsSupplies = false)
        {
            Bench = new PartTestBench(seed: 1, modelsSupplies);
            Part = Bench.Place(Hc1G00.Data, new Hc1G00());
            A = Wire(Hc1G00.InputA);
            B = Wire(Hc1G00.InputB);
            Y = Wire(Hc1G00.Output);
            Vcc = Wire(Hc1G00.Vcc);
            Gnd = Wire(Hc1G00.Gnd);
        }

        public PartTestBench Bench { get; }
        public BenchPart Part { get; }
        public BenchNet A { get; }
        public BenchNet B { get; }
        public BenchNet Y { get; }
        public BenchNet Vcc { get; }
        public BenchNet Gnd { get; }

        private BenchNet Wire(int pin)
        {
            var net = Bench.AddNet();
            Bench.Connect(Part, pin, net);
            return net;
        }
    }
}
