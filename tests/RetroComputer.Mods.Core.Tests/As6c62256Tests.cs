using RetroComputer.Modding;
using RetroComputer.Modding.Testing;

namespace RetroComputer.Mods.Core.Tests;

/// <summary>The AS6C62256 RAM on the part test bench: written while CE and WE are low, its bytes drawn from the Seed at power-on.</summary>
public sealed class As6c62256Tests
{
    [Fact]
    public void The_AS6C62256_is_a_wide_28_pin_DIP_with_the_pinout_of_the_28C256_and_the_names_of_its_datasheet()
    {
        var data = As6c62256.Data;

        Assert.Equal("core.as6c62256", data.Id);
        Assert.Equal("core.part.as6c62256", data.NameKey);
        Assert.Equal(new DipPackage(28, DipWidth.Wide), data.Package);
        Assert.Equal(new Money(1000), data.Price);
        Assert.Equal(
            ["A14", "A12", "A7", "A6", "A5", "A4", "A3", "A2", "A1", "A0", "DQ0", "DQ1", "DQ2", "VSS",
             "DQ3", "DQ4", "DQ5", "DQ6", "DQ7", "CE", "A10", "OE", "A11", "A9", "A8", "A13", "WE", "VCC"],
            data.Pins.Select(pin => pin.Name));
        Assert.Equal(PinKind.Ground, data.Pins[As6c62256.Vss - 1].Kind);
        Assert.Equal(PinKind.Power, data.Pins[As6c62256.Vcc - 1].Kind);
        for (var bit = 0; bit < 15; bit++)
            Assert.Equal($"A{bit}", data.Pins[As6c62256.AddressPins[bit] - 1].Name);
        for (var bit = 0; bit < 8; bit++)
            Assert.Equal($"DQ{bit}", data.Pins[As6c62256.DataPins[bit] - 1].Name);
        Assert.Equal(At28C256.Data.Pins.Select(pin => pin.Kind), data.Pins.Select(pin => pin.Kind));
        Assert.Equal(At28C256.AddressPins.ToArray(), As6c62256.AddressPins.ToArray());
        Assert.Equal(At28C256.DataPins.ToArray(), As6c62256.DataPins.ToArray());
        Assert.Equal((At28C256.Ce, At28C256.Oe, At28C256.We), (As6c62256.Ce, As6c62256.Oe, As6c62256.We));
    }

    [Fact]
    public void It_has_no_content_of_its_own_to_save_with_the_build_and_one_grade()
    {
        var data = As6c62256.Data;

        Assert.Null(data.Content);
        Assert.Single(data.Grades);
        Assert.Null(data.Socket);
    }

    // Reading.

    [Fact]
    public void With_CE_and_OE_low_and_WE_high_it_drives_the_byte_at_the_address_at_once()
    {
        var ram = new Ram(seed: 1);
        ram.Write(0x1234, 0x5A);
        ram.Write(0x1235, 0xA5);

        ram.Select(ce: false, oe: false, we: true);
        ram.Address(0x1234);
        Assert.Equal(Strong(0x5A), ram.Data());
        ram.Address(0x1235);
        Assert.Equal(Strong(0xA5), ram.Data());
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, true)]
    public void Unless_CE_and_OE_are_low_and_WE_high_or_CE_and_WE_low_its_outputs_are_released(bool ce, bool oe, bool we)
    {
        var ram = new Ram(seed: 1);
        ram.Address(0x7FFD);

        ram.Select(ce, oe, we);

        Assert.All(ram.Data(), value => Assert.Equal(NetValue.Z, value));
    }

    [Fact]
    public void An_address_line_at_no_level_during_a_read_puts_X_on_every_output()
    {
        var ram = new Ram(seed: 1);
        ram.Select(ce: false, oe: false, we: true);
        ram.Address(0x0001);

        ram.Bench.Drive(ram.AddressNets[3], NetValue.X);

        Assert.All(ram.Data(), value => Assert.Equal(NetValue.X, value));
    }

    [Fact]
    public void An_address_line_at_no_level_during_a_read_does_not_change_a_byte()
    {
        var ram = new Ram(seed: 1);
        ram.Address(0x0008);
        ram.Write(0x0008, 0x11);
        ram.Select(ce: false, oe: false, we: true);

        ram.Bench.Drive(ram.AddressNets[3], NetValue.X);
        ram.Bench.Drive(ram.AddressNets[3], NetValue.Strong1);

        Assert.Equal(Strong(0x11), ram.Data());
    }

    // Writing.

    [Fact]
    public void While_CE_and_WE_are_low_whatever_OE_the_byte_on_the_bus_goes_to_the_address()
    {
        foreach (var oe in new[] { false, true })
        {
            var ram = new Ram(seed: 3);
            ram.Address(0x2345);
            ram.DriveData(0xC3);

            ram.Select(ce: false, oe: oe, we: false);

            Assert.Equal(0xC3, ram.ReadBack(0x2345));
        }
    }

    [Fact]
    public void While_writing_its_outputs_are_released_and_the_other_driver_of_the_bus_keeps_it()
    {
        var ram = new Ram(seed: 3);
        ram.Address(0x0010);
        ram.Select(ce: false, oe: false, we: true);
        var before = ram.Data();
        Assert.All(before, value => Assert.NotEqual(NetValue.Z, value));
        ram.DriveData(0x3C);

        ram.Select(ce: false, oe: false, we: false);

        Assert.Equal(Strong(0x3C), ram.Data());
        Assert.Equal(0x3C, ram.ReadBack(0x0010));
    }

    [Fact]
    public void The_byte_on_the_bus_is_followed_while_the_write_lasts_and_the_last_one_stays()
    {
        var ram = new Ram(seed: 4);
        ram.Address(0x0100);
        ram.DriveData(0x01);
        ram.Select(ce: false, oe: true, we: false);

        ram.DriveData(0x02);
        ram.DriveData(0xFE);

        ram.Select(ce: true, oe: true, we: true);
        ram.DriveData(0x77);
        Assert.Equal(0xFE, ram.ReadBack(0x0100));
    }

    [Fact]
    public void An_address_that_moves_during_the_write_writes_the_new_address_too()
    {
        var ram = new Ram(seed: 5);
        ram.Write(0x01FF, 0x00);
        ram.Write(0x01FE, 0x00);
        ram.DriveData(0xAB);
        ram.Address(0x01FF);
        ram.Select(ce: false, oe: true, we: false);

        ram.Address(0x01FE);
        ram.DriveData(0xCD);

        Assert.Equal(0xAB, ram.ReadBack(0x01FF));
        Assert.Equal(0xCD, ram.ReadBack(0x01FE));
    }

    [Fact]
    public void Nothing_is_written_while_CE_or_WE_is_high()
    {
        var ram = new Ram(seed: 6);
        ram.Write(0x0042, 0x11);
        ram.DriveData(0xEE);
        ram.Address(0x0042);

        ram.Select(ce: true, oe: true, we: false);
        ram.Select(ce: false, oe: true, we: true);
        ram.Select(ce: true, oe: false, we: true);

        Assert.Equal(0x11, ram.ReadBack(0x0042));
    }

    [Fact]
    public void An_undefined_OE_does_not_matter_to_a_write_and_an_undefined_CE_or_WE_stops_it()
    {
        var withOe = new Ram(seed: 7);
        withOe.Address(0x0099);
        withOe.DriveData(0x5E);
        withOe.Select(ce: false, oe: null, we: false);
        Assert.Equal(0x5E, withOe.ReadBack(0x0099));

        var withCe = new Ram(seed: 7);
        withCe.Write(0x0099, 0x01);
        withCe.Address(0x0099);
        withCe.DriveData(0x5E);
        withCe.Select(ce: null, oe: true, we: false);
        Assert.Equal(0x01, withCe.ReadBack(0x0099));

        var withWe = new Ram(seed: 7);
        withWe.Write(0x0099, 0x01);
        withWe.Address(0x0099);
        withWe.DriveData(0x5E);
        withWe.Select(ce: false, oe: true, we: null);
        Assert.Equal(0x01, withWe.ReadBack(0x0099));
    }

    [Fact]
    public void An_undefined_OE_or_WE_or_CE_during_what_would_be_a_read_releases_the_outputs()
    {
        foreach (var undefined in new[] { 0, 1, 2 })
        {
            var ram = new Ram(seed: 7);
            ram.Address(0x0042);
            ram.Select(ce: false, oe: false, we: true);
            Assert.All(ram.Data(), value => Assert.NotEqual(NetValue.Z, value));

            ram.Select(ce: undefined == 0 ? null : false, oe: undefined == 1 ? null : false, we: undefined == 2 ? null : true);

            Assert.All(ram.Data(), value => Assert.Equal(NetValue.Z, value));
        }
    }

    [Fact]
    public void A_data_bit_at_no_level_during_a_write_is_drawn_from_the_Seed_and_the_other_bits_go_in_as_they_are()
    {
        var results = new HashSet<int>();
        foreach (var seed in Enumerable.Range(1, 40))
        {
            var ram = new Ram((ulong)seed);
            ram.Address(0x0200);
            ram.DriveData(0b1010_0000 | 0b0000_0101);
            ram.Bench.Drive(ram.DataNets[1], NetValue.X);
            ram.Select(ce: false, oe: true, we: false);

            var value = ram.ReadBack(0x0200);

            Assert.Equal(0b1010_0101, value & ~0b10);
            results.Add(value);
        }
        Assert.Equal([0b1010_0101, 0b1010_0111], results.Order());
    }

    [Fact]
    public void An_address_bit_at_no_level_during_a_write_sends_the_byte_to_one_address_chosen_from_the_Seed()
    {
        var goesTo = new HashSet<int>();
        foreach (var seed in Enumerable.Range(1, 40))
        {
            var ram = new Ram((ulong)seed);
            ram.Write(0x0100, 0x00);
            ram.Write(0x0101, 0x00);
            ram.Address(0x0100);
            ram.Bench.Drive(ram.AddressNets[0], NetValue.X);
            ram.DriveData(0x99);
            ram.Select(ce: false, oe: true, we: false);

            var written = new[] { 0x0100, 0x0101 }.Count(address => ram.ReadBack(address) == 0x99);
            Assert.Equal(1, written);
            goesTo.Add(ram.ReadBack(0x0100) == 0x99 ? 0x0100 : 0x0101);
        }
        Assert.Equal([0x0100, 0x0101], goesTo.Order());
    }

    [Fact]
    public void The_same_Seed_draws_the_same_doubtful_bits()
    {
        int Run()
        {
            var ram = new Ram(seed: 11);
            ram.Address(0x0300);
            ram.DriveData(0x0F);
            ram.Bench.Drive(ram.DataNets[7], NetValue.X);
            ram.Bench.Drive(ram.DataNets[6], NetValue.X);
            ram.Select(ce: false, oe: true, we: false);
            return ram.ReadBack(0x0300);
        }

        Assert.Equal(Run(), Run());
    }

    // Power-on.

    [Fact]
    public void Its_32768_bytes_are_drawn_from_the_Seed_at_power_on_the_same_Seed_the_same_bytes_another_the_other_ones()
    {
        var one = new Ram(seed: 1).All();
        var again = new Ram(seed: 1).All();
        var other = new Ram(seed: 2).All();

        Assert.Equal(As6c62256.Size, one.Length);
        Assert.Equal(one, again);
        Assert.NotEqual(one, other);
        Assert.InRange(one.Distinct().Count(), 250, 256);
        Assert.InRange(one.Sum(value => (long)value), 32768L * 120, 32768L * 135);
    }

    [Fact]
    public void Power_back_on_through_VCC_alone_draws_the_bytes_again_from_the_Seed_and_the_build_keeps_none()
    {
        var ram = new Ram(seed: 9, modelsSupplies: true);
        ram.Bench.Drive(ram.Vcc, NetValue.Strong1);
        ram.Bench.Drive(ram.Vss, NetValue.Strong0);
        var first = ram.All();
        ram.Write(0x0123, (byte)(first[0x0123] ^ 0xFF));
        Assert.NotEqual(first[0x0123], ram.ReadBack(0x0123));

        ram.Bench.Drive(ram.Vcc, NetValue.Strong0);
        ram.Select(ce: false, oe: false, we: true);
        Assert.All(ram.Data(), value => Assert.Equal(NetValue.Z, value));
        ram.Bench.Drive(ram.Vcc, NetValue.Strong1);
        var second = ram.All();

        Assert.NotEqual(first, second);
        var replay = new Ram(seed: 9, modelsSupplies: true);
        replay.Bench.Drive(replay.Vcc, NetValue.Strong1);
        replay.Bench.Drive(replay.Vss, NetValue.Strong0);
        replay.All();
        replay.Write(0x0123, (byte)(first[0x0123] ^ 0xFF));
        replay.Bench.Drive(replay.Vcc, NetValue.Strong0);
        replay.Bench.Drive(replay.Vcc, NetValue.Strong1);
        Assert.Equal(second, replay.All());
    }

    [Fact]
    public void Without_power_its_outputs_stay_released()
    {
        var ram = new Ram(seed: 9, modelsSupplies: true);
        ram.Address(0x0001);
        ram.Select(ce: false, oe: false, we: true);

        Assert.False(ram.Bench.IsPowered(ram.Part));
        Assert.All(ram.Data(), value => Assert.Equal(NetValue.Z, value));

        ram.Bench.Drive(ram.Vcc, NetValue.Strong1);
        ram.Bench.Drive(ram.Vss, NetValue.Strong0);

        Assert.True(ram.Bench.IsPowered(ram.Part));
        Assert.All(ram.Data(), value => Assert.NotEqual(NetValue.Z, value));
    }

    [Fact]
    public void It_draws_its_silkscreen_untranslated_over_its_package()
    {
        var pins = Enumerable.Range(0, 28)
            .Select(index => index < 14 ? new PaintPoint(index * 100, 0) : new PaintPoint((27 - index) * 100, -600))
            .ToList();
        var painter = new RecordingPainter(pins);

        As6c62256.Data.Drawing!.Draw(painter);

        var texts = painter.Calls.OfType<TextCall>().ToList();
        Assert.Equal(["AS6C62256", "55PCN"], texts.Select(text => text.Text.Text));
        Assert.All(texts, text => Assert.False(text.Text.IsKey));
        Assert.All(texts, text => Assert.InRange(text.At.X, 600, 700));
        Assert.All(texts, text => Assert.InRange(text.At.Y, -555, -45));
    }

    private static NetValue[] Strong(int value) =>
        [.. Enumerable.Range(0, 8).Select(bit => (value >> bit & 1) != 0 ? NetValue.Strong1 : NetValue.Strong0)];

    /// <summary>An AS6C62256 on the bench, each pin on a net of its own; its data nets are driven from the outside by the test.</summary>
    private sealed class Ram
    {
        public Ram(ulong seed, bool modelsSupplies = false)
        {
            Bench = new PartTestBench(seed, modelsSupplies);
            Part = Bench.Place(As6c62256.Data, new As6c62256());
            AddressNets = new BenchNet[15];
            for (var bit = 0; bit < 15; bit++)
                AddressNets[bit] = Wire(As6c62256.AddressPins[bit]);
            DataNets = new BenchNet[8];
            for (var bit = 0; bit < 8; bit++)
                DataNets[bit] = Wire(As6c62256.DataPins[bit]);
            Ce = Wire(As6c62256.Ce);
            Oe = Wire(As6c62256.Oe);
            We = Wire(As6c62256.We);
            Vcc = Wire(As6c62256.Vcc);
            Vss = Wire(As6c62256.Vss);
        }

        public PartTestBench Bench { get; }
        public BenchPart Part { get; }
        public BenchNet[] AddressNets { get; }
        public BenchNet[] DataNets { get; }
        public BenchNet Ce { get; }
        public BenchNet Oe { get; }
        public BenchNet We { get; }
        public BenchNet Vcc { get; }
        public BenchNet Vss { get; }

        /// <summary>Sets the three controls: low, high, or at no level (<see langword="null"/>).</summary>
        public void Select(bool? ce, bool? oe, bool? we)
        {
            // Whatever lets go goes first, so that no pin passes through a level that would write.
            if (ce != false) Bench.Drive(Ce, Level(ce));
            if (we != false) Bench.Drive(We, Level(we));
            Bench.Drive(Oe, Level(oe));
            if (ce == false) Bench.Drive(Ce, Level(ce));
            if (we == false) Bench.Drive(We, Level(we));
        }

        public void Address(int address)
        {
            for (var bit = 0; bit < 15; bit++)
                Bench.Drive(AddressNets[bit], Level((address >> bit & 1) != 0));
        }

        /// <summary>What the processor puts on the bus, driven from the test.</summary>
        public void DriveData(int value)
        {
            for (var bit = 0; bit < 8; bit++)
                Bench.Drive(DataNets[bit], Level((value >> bit & 1) != 0));
        }

        public NetValue[] Data() => [.. DataNets.Select(Bench.Read)];

        /// <summary>Writes a byte the way a processor does: address, byte, then CE and WE low, then both back high.</summary>
        public void Write(int address, byte value)
        {
            Select(ce: true, oe: true, we: true);
            Address(address);
            DriveData(value);
            Select(ce: false, oe: true, we: false);
            Select(ce: true, oe: true, we: true);
            Release();
        }

        /// <summary>Reads a byte through the pins, the outside letting go of the bus.</summary>
        public int ReadBack(int address)
        {
            Select(ce: true, oe: true, we: true);
            Release();
            Select(ce: false, oe: false, we: true);
            Address(address);
            return Value(Data());
        }

        public byte[] All()
        {
            var bytes = new byte[As6c62256.Size];
            Select(ce: true, oe: true, we: true);
            Release();
            Select(ce: false, oe: false, we: true);
            for (var address = 0; address < bytes.Length; address++)
            {
                Address(address);
                bytes[address] = (byte)Value(Data());
            }
            return bytes;
        }

        private void Release()
        {
            foreach (var net in DataNets)
                Bench.Drive(net, NetValue.Z);
        }

        private static int Value(NetValue[] data)
        {
            var value = 0;
            for (var bit = 0; bit < data.Length; bit++)
            {
                Assert.True(data[bit] == NetValue.Strong1 || data[bit] == NetValue.Strong0, $"DQ{bit} is {data[bit]}");
                if (data[bit] == NetValue.Strong1)
                    value |= 1 << bit;
            }
            return value;
        }

        private static NetValue Level(bool? high) => high is null ? NetValue.X : high.Value ? NetValue.Strong1 : NetValue.Strong0;

        private BenchNet Wire(int pin)
        {
            var net = Bench.AddNet();
            Bench.Connect(Part, pin, net);
            return net;
        }
    }
}
