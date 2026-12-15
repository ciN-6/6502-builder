using RetroComputer.Modding;
using RetroComputer.Modding.Testing;

namespace RetroComputer.Mods.Core.Tests;

/// <summary>The 28C256 EEPROM on the part test bench: read only, its bytes given by the build.</summary>
public sealed class At28C256Tests
{
    [Fact]
    public void The_28C256_is_a_wide_28_pin_DIP_holding_32_KiB_erased_to_FF()
    {
        var data = At28C256.Data;

        Assert.Equal("core.at28c256", data.Id);
        Assert.Equal("core.part.at28c256", data.NameKey);
        Assert.Equal(new DipPackage(28, DipWidth.Wide), data.Package);
        Assert.Equal(
            ["A14", "A12", "A7", "A6", "A5", "A4", "A3", "A2", "A1", "A0", "I/O0", "I/O1", "I/O2", "GND",
             "I/O3", "I/O4", "I/O5", "I/O6", "I/O7", "CE", "A10", "OE", "A11", "A9", "A8", "A13", "WE", "VCC"],
            data.Pins.Select(pin => pin.Name));
        Assert.Equal(PinKind.Ground, data.Pins[At28C256.Gnd - 1].Kind);
        Assert.Equal(PinKind.Power, data.Pins[At28C256.Vcc - 1].Kind);
        Assert.Equal(new ContentData(32768, 0xFF), data.Content);
        for (var bit = 0; bit < 15; bit++)
            Assert.Equal($"A{bit}", data.Pins[At28C256.AddressPins[bit] - 1].Name);
        for (var bit = 0; bit < 8; bit++)
            Assert.Equal($"I/O{bit}", data.Pins[At28C256.DataPins[bit] - 1].Name);
    }

    [Theory]
    [InlineData(0x0000, 0x00)]
    [InlineData(0x0001, 0x01)]
    [InlineData(0x1234, 0x5A)]
    [InlineData(0x7FFC, 0x00)]
    [InlineData(0x7FFD, 0x80)]
    [InlineData(0x7FFF, 0xC3)]
    public void With_CE_and_OE_low_and_WE_high_it_drives_the_byte_at_the_address(int address, int expected)
    {
        var content = TestContent();
        var rom = new Rom(content);

        rom.Select(ce: false, oe: false, we: true);
        rom.Address(address);

        Assert.Equal(expected, content[address]);
        Assert.Equal(Strong(expected), rom.Data());
    }

    [Fact]
    public void It_follows_the_address_as_it_changes()
    {
        var rom = new Rom(TestContent());
        rom.Select(ce: false, oe: false, we: true);

        rom.Address(0x7FFC);
        Assert.Equal(Strong(0x00), rom.Data());
        rom.Address(0x7FFD);
        Assert.Equal(Strong(0x80), rom.Data());
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(false, false, false)]
    [InlineData(true, true, true)]
    public void Unless_CE_and_OE_are_low_and_WE_high_its_outputs_are_released(bool ce, bool oe, bool we)
    {
        var rom = new Rom(TestContent());
        rom.Address(0x7FFD);

        rom.Select(ce, oe, we);

        Assert.All(rom.Data(), value => Assert.Equal(NetValue.Z, value));
    }

    [Fact]
    public void A_new_one_is_erased_every_byte_reading_FF()
    {
        var rom = new Rom(content: null);
        rom.Select(ce: false, oe: false, we: true);

        foreach (var address in new[] { 0x0000, 0x4000, 0x7FFF })
        {
            rom.Address(address);
            Assert.Equal(Strong(0xFF), rom.Data());
        }
    }

    [Fact]
    public void An_address_line_at_no_level_puts_X_on_every_output()
    {
        var rom = new Rom(TestContent());
        rom.Select(ce: false, oe: false, we: true);
        rom.Address(0x0001);

        rom.Bench.Drive(rom.AddressNets[3], NetValue.X);

        Assert.All(rom.Data(), value => Assert.Equal(NetValue.X, value));
    }

    [Fact]
    public void Without_power_its_outputs_stay_released_and_with_it_back_it_reads_the_same_bytes()
    {
        var rom = new Rom(TestContent(), modelsSupplies: true);
        rom.Select(ce: false, oe: false, we: true);
        rom.Address(0x1234);

        Assert.False(rom.Bench.IsPowered(rom.Part));
        Assert.All(rom.Data(), value => Assert.Equal(NetValue.Z, value));

        rom.Bench.Drive(rom.Vcc, NetValue.Strong1);
        rom.Bench.Drive(rom.Gnd, NetValue.Strong0);

        Assert.True(rom.Bench.IsPowered(rom.Part));
        Assert.Equal(Strong(0x5A), rom.Data());

        rom.Bench.Drive(rom.Vcc, NetValue.Strong0);
        Assert.All(rom.Data(), value => Assert.Equal(NetValue.Z, value));

        rom.Bench.Drive(rom.Vcc, NetValue.Strong1);
        Assert.Equal(Strong(0x5A), rom.Data());
    }

    [Fact]
    public void It_draws_its_silkscreen_untranslated_over_its_package()
    {
        var pins = Enumerable.Range(0, 28)
            .Select(index => index < 14 ? new PaintPoint(index * 100, 0) : new PaintPoint((27 - index) * 100, -600))
            .ToList();
        var painter = new RecordingPainter(pins);

        At28C256.Data.Drawing!.Draw(painter);

        var texts = painter.Calls.OfType<TextCall>().ToList();
        Assert.Equal(["AT28C256", "15PU"], texts.Select(text => text.Text.Text));
        Assert.All(texts, text => Assert.False(text.Text.IsKey));
        Assert.All(texts, text => Assert.InRange(text.At.X, 600, 700));
        Assert.All(texts, text => Assert.InRange(text.At.Y, -555, -45));
    }

    /// <summary>Each address's byte: a pattern, with a reset vector of <c>$8000</c> and a few marked bytes.</summary>
    private static byte[] TestContent()
    {
        var content = new byte[At28C256.Size];
        for (var address = 0; address < content.Length; address++)
            content[address] = (byte)address;
        content[0x1234] = 0x5A;
        content[0x7FFC] = 0x00;
        content[0x7FFD] = 0x80;
        content[0x7FFF] = 0xC3;
        return content;
    }

    private static NetValue[] Strong(int value) =>
        [.. Enumerable.Range(0, 8).Select(bit => (value >> bit & 1) != 0 ? NetValue.Strong1 : NetValue.Strong0)];

    /// <summary>A 28C256 on the bench, each pin on a net of its own.</summary>
    private sealed class Rom
    {
        public Rom(byte[]? content, bool modelsSupplies = false)
        {
            Bench = new PartTestBench(seed: 1, modelsSupplies);
            Part = Bench.Place(At28C256.Data, new At28C256(), content: content);
            AddressNets = new BenchNet[15];
            for (var bit = 0; bit < 15; bit++)
                AddressNets[bit] = Wire(At28C256.AddressPins[bit]);
            DataNets = new BenchNet[8];
            for (var bit = 0; bit < 8; bit++)
                DataNets[bit] = Wire(At28C256.DataPins[bit]);
            Ce = Wire(At28C256.Ce);
            Oe = Wire(At28C256.Oe);
            We = Wire(At28C256.We);
            Vcc = Wire(At28C256.Vcc);
            Gnd = Wire(At28C256.Gnd);
        }

        public PartTestBench Bench { get; }
        public BenchPart Part { get; }
        public BenchNet[] AddressNets { get; }
        public BenchNet[] DataNets { get; }
        public BenchNet Ce { get; }
        public BenchNet Oe { get; }
        public BenchNet We { get; }
        public BenchNet Vcc { get; }
        public BenchNet Gnd { get; }

        public void Select(bool ce, bool oe, bool we)
        {
            Bench.Drive(Ce, Level(ce));
            Bench.Drive(Oe, Level(oe));
            Bench.Drive(We, Level(we));
        }

        public void Address(int address)
        {
            for (var bit = 0; bit < 15; bit++)
                Bench.Drive(AddressNets[bit], Level((address >> bit & 1) != 0));
        }

        public NetValue[] Data() => [.. DataNets.Select(Bench.Read)];

        private static NetValue Level(bool high) => high ? NetValue.Strong1 : NetValue.Strong0;

        private BenchNet Wire(int pin)
        {
            var net = Bench.AddNet();
            Bench.Connect(Part, pin, net);
            return net;
        }
    }
}
