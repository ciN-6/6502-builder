using RetroComputer.Modding;
using RetroComputer.Modding.Testing;

namespace RetroComputer.Mods.Core.Tests;

/// <summary>The 74HC00 on the part test bench: four two-input NAND gates, strong outputs, released without power.</summary>
public sealed class Hc00Tests
{
    [Fact]
    public void The_74HC00_is_a_narrow_14_pin_DIP_with_the_standard_pinout()
    {
        var data = Hc00.Data;

        Assert.Equal("core.74hc00", data.Id);
        Assert.Equal("core.part.74hc00", data.NameKey);
        Assert.Equal(new DipPackage(14, DipWidth.Narrow), data.Package);
        Assert.Equal(
            ["1A", "1B", "1Y", "2A", "2B", "2Y", "GND", "3Y", "3A", "3B", "4Y", "4A", "4B", "VCC"],
            data.Pins.Select(pin => pin.Name));
        Assert.Equal(PinKind.Ground, data.Pins[Hc00.Gnd - 1].Kind);
        Assert.Equal(PinKind.Power, data.Pins[Hc00.Vcc - 1].Kind);
        for (var gate = 0; gate < 4; gate++)
        {
            Assert.Equal(PinKind.Input, data.Pins[Hc00.InputA[gate] - 1].Kind);
            Assert.Equal(PinKind.Input, data.Pins[Hc00.InputB[gate] - 1].Kind);
            Assert.Equal(PinKind.PushPull, data.Pins[Hc00.Output[gate] - 1].Kind);
            Assert.Equal($"{gate + 1}Y", data.Pins[Hc00.Output[gate] - 1].Name);
        }
    }

    [Theory]
    [InlineData(false, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    public void Each_of_the_four_gates_follows_the_NAND_truth_table(bool a, bool b, bool y)
    {
        var chip = new Chip();

        for (var gate = 0; gate < 4; gate++)
        {
            chip.Bench.Drive(chip.A[gate], Strong(a));
            chip.Bench.Drive(chip.B[gate], Strong(b));
        }

        Assert.All(chip.Y, net => Assert.Equal(Strong(y), chip.Bench.Read(net)));
    }

    [Fact]
    public void The_gates_are_independent()
    {
        var chip = new Chip();
        for (var gate = 0; gate < 4; gate++)
        {
            chip.Bench.Drive(chip.A[gate], NetValue.Strong1);
            chip.Bench.Drive(chip.B[gate], NetValue.Strong1);
        }

        chip.Bench.Drive(chip.A[2], NetValue.Strong0);

        Assert.Equal(
            [NetValue.Strong0, NetValue.Strong0, NetValue.Strong1, NetValue.Strong0],
            chip.Y.Select(chip.Bench.Read));
    }

    [Fact]
    public void A_gate_with_both_inputs_tied_together_is_an_inverter_at_once()
    {
        var bench = new PartTestBench(seed: 1);
        var part = bench.Place(Hc00.Data, new Hc00());
        var (a15, ce) = (bench.AddNet(), bench.AddNet());
        bench.Connect(part, 12, a15);
        bench.Connect(part, 13, a15);
        bench.Connect(part, 11, ce);

        bench.Drive(a15, NetValue.Strong1);
        Assert.Equal(NetValue.Strong0, bench.Read(ce));
        Assert.Equal(0, bench.Now);

        bench.Drive(a15, NetValue.Strong0);
        Assert.Equal(NetValue.Strong1, bench.Read(ce));
    }

    [Fact]
    public void Weak_levels_count_as_levels()
    {
        var chip = new Chip();

        chip.Bench.Drive(chip.A[0], NetValue.Weak1);
        chip.Bench.Drive(chip.B[0], NetValue.Weak1);
        Assert.Equal(NetValue.Strong0, chip.Bench.Read(chip.Y[0]));

        chip.Bench.Drive(chip.B[0], NetValue.Weak0);
        Assert.Equal(NetValue.Strong1, chip.Bench.Read(chip.Y[0]));
    }

    [Fact]
    public void An_input_at_no_level_gives_no_level_unless_the_other_input_is_low()
    {
        var chip = new Chip();

        // On the bench a floating input reads Z (the engine gives noise instead).
        chip.Bench.Drive(chip.B[0], NetValue.Strong1);
        Assert.Equal(NetValue.X, chip.Bench.Read(chip.Y[0]));

        chip.Bench.Drive(chip.A[0], NetValue.X);
        Assert.Equal(NetValue.X, chip.Bench.Read(chip.Y[0]));

        // A 0 on either input forces the output to 1, whatever the other.
        chip.Bench.Drive(chip.B[0], NetValue.Strong0);
        Assert.Equal(NetValue.Strong1, chip.Bench.Read(chip.Y[0]));
    }

    [Fact]
    public void Without_power_its_outputs_are_released_and_with_it_back_they_drive_again()
    {
        var chip = new Chip(modelsSupplies: true);
        for (var gate = 0; gate < 4; gate++)
        {
            chip.Bench.Drive(chip.A[gate], NetValue.Strong0);
            chip.Bench.Drive(chip.B[gate], NetValue.Strong1);
        }

        Assert.False(chip.Bench.IsPowered(chip.Part));
        Assert.All(chip.Y, net => Assert.Equal(NetValue.Z, chip.Bench.Read(net)));

        chip.Bench.Drive(chip.Vcc, NetValue.Strong1);
        chip.Bench.Drive(chip.Gnd, NetValue.Strong0);
        Assert.True(chip.Bench.IsPowered(chip.Part));
        Assert.All(chip.Y, net => Assert.Equal(NetValue.Strong1, chip.Bench.Read(net)));

        chip.Bench.Drive(chip.Vcc, NetValue.Strong0);
        Assert.All(chip.Y, net => Assert.Equal(NetValue.Z, chip.Bench.Read(net)));
    }

    [Fact]
    public void Its_silkscreen_reads_74HC00_untranslated()
    {
        Assert.Same(Hc00.Data.Drawing, new Hc00Part().Drawing);
        Assert.Equal("74HC00", Hc00Drawing.Marking);
    }

    private static NetValue Strong(bool high) => high ? NetValue.Strong1 : NetValue.Strong0;

    /// <summary>A 74HC00 on the bench, every pin on a net of its own.</summary>
    private sealed class Chip
    {
        public Chip(bool modelsSupplies = false)
        {
            Bench = new PartTestBench(seed: 1, modelsSupplies);
            Part = Bench.Place(Hc00.Data, new Hc00());
            A = [.. Enumerable.Range(0, 4).Select(gate => Wire(Hc00.InputA[gate]))];
            B = [.. Enumerable.Range(0, 4).Select(gate => Wire(Hc00.InputB[gate]))];
            Y = [.. Enumerable.Range(0, 4).Select(gate => Wire(Hc00.Output[gate]))];
            Vcc = Wire(Hc00.Vcc);
            Gnd = Wire(Hc00.Gnd);
        }

        public PartTestBench Bench { get; }
        public BenchPart Part { get; }
        public BenchNet[] A { get; }
        public BenchNet[] B { get; }
        public BenchNet[] Y { get; }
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
