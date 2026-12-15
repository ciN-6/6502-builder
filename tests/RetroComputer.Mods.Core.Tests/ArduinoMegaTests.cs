using RetroComputer.Modding;
using RetroComputer.Modding.Testing;

namespace RetroComputer.Mods.Core.Tests;

/// <summary>The Arduino Mega on the part test bench, running the bus monitor's sketch.</summary>
public sealed class ArduinoMegaTests
{
    /// <summary>A bench with the Arduino placed and a net on its clock, R/W, each address and data line and its GND.</summary>
    private sealed class Rig
    {
        public Rig(ulong seed = 1, bool grounded = true)
        {
            Bench = new PartTestBench(seed);
            Arduino = Bench.Place(ArduinoMega.Data, new ArduinoMega());
            Clock = Wire(ArduinoMega.Clock);
            ReadWrite = Wire(ArduinoMega.ReadWrite);
            Address = [.. ArduinoMega.AddressPins.Select(Wire)];
            Data = [.. ArduinoMega.DataPins.Select(Wire)];
            Ground = Wire(ArduinoMega.GroundPins[^1]);
            Bench.Drive(Clock, NetValue.Strong0);
            if (grounded)
                Bench.Drive(Ground, NetValue.Strong0);
            // The clock floated while it was wired, and its noise may already have logged a cycle or two.
            Bench.Advance(1000);
            _before = (int)Reading[ArduinoMega.CountOffset];
        }

        private readonly int _before;

        public PartTestBench Bench { get; }
        public BenchPart Arduino { get; }
        public BenchNet Clock { get; }
        public BenchNet ReadWrite { get; }
        public BenchNet Ground { get; }

        /// <summary>A15 first.</summary>
        public BenchNet[] Address { get; }

        /// <summary>D7 first.</summary>
        public BenchNet[] Data { get; }

        public ReadOnlySpan<double> Reading => Bench.Reading(Arduino);

        /// <summary>How many cycles were logged since the rig was set up.</summary>
        public double Count => Reading[ArduinoMega.CountOffset] - _before;

        public BenchNet Wire(int pin)
        {
            var net = Bench.AddNet();
            Bench.Connect(Arduino, pin, net);
            return net;
        }

        public void Put(int address, int data, bool read)
        {
            for (var bit = 0; bit < 16; bit++)
                Bench.Drive(Address[bit], (address >> (15 - bit) & 1) == 1 ? NetValue.Strong1 : NetValue.Strong0);
            for (var bit = 0; bit < 8; bit++)
                Bench.Drive(Data[bit], (data >> (7 - bit) & 1) == 1 ? NetValue.Strong1 : NetValue.Strong0);
            Bench.Drive(ReadWrite, read ? NetValue.Strong1 : NetValue.Strong0);
        }

        /// <summary>One clock pulse: a rising edge, the sketch's read, the falling edge.</summary>
        public void Pulse()
        {
            Bench.Drive(Clock, NetValue.Strong1);
            Bench.Advance(1000);
            Bench.Drive(Clock, NetValue.Strong0);
            Bench.Advance(1000);
        }

        /// <summary>Cycle <paramref name="k"/>, counted from 1 since the rig was set up, as the ring holds it.</summary>
        public (int Address, int Data, int ReadWrite) Cycle(int k)
        {
            var slot = (_before + k - 1) % ArduinoMega.RingLength;
            var reading = Reading;
            return ((int)reading[ArduinoMega.AddressOffset + slot], (int)reading[ArduinoMega.DataOffset + slot], (int)reading[ArduinoMega.ReadWriteOffset + slot]);
        }
    }

    [Fact]
    public void It_is_an_instrument_off_the_breadboard_with_its_pins_in_headers_and_its_reading_laid_out()
    {
        var data = ArduinoMega.Data;

        Assert.Equal(("core.arduino-mega", "core.part.arduino-mega"), (data.Id, data.NameKey));
        Assert.True(data.IsEquipment);
        var board = Assert.IsType<HeaderPackage>(data.Package);
        Assert.Equal(86, board.PinCount);
        Assert.Equal(["22", "52", "39", "53", "2", "3"], new[] { 22, 52, 39, 53, 2, 3 }.Select(pin => data.Pins[pin - 1].Name));
        Assert.Equal(["0", "A0", "A15"], new[] { 54, 55, 70 }.Select(pin => data.Pins[pin - 1].Name));
        Assert.All(ArduinoMega.GroundPins, pin => Assert.Equal("GND", data.Pins[pin - 1].Name));
        Assert.Equal(ArduinoMega.GroundPins, Assert.Single(data.Contacts).Pins);
        Assert.All(data.Pins, pin => Assert.True(
            pin.Kind == (pin.Number is 2 or 3 or (>= 22 and <= 53) || pin.Name == "GND" ? PinKind.Input : PinKind.NotConnected), pin.Name));
        Assert.Equal(board.PinOffset(22) + new PaintPoint(0, 100), board.PinOffset(24));
        Assert.Equal(board.PinOffset(22) + new PaintPoint(100, 0), board.PinOffset(23));
        Assert.Equal(["count", "address", "data", "rw", "levels"], data.Reading!.Fields.Select(field => field.Id));
        Assert.Equal(
            (ArduinoMega.CountOffset, ArduinoMega.AddressOffset, ArduinoMega.DataOffset, ArduinoMega.ReadWriteOffset, ArduinoMega.LevelsOffset),
            (data.Reading.Offset("count"), data.Reading.Offset("address"), data.Reading.Offset("data"), data.Reading.Offset("rw"), data.Reading.Offset("levels")));
        Assert.NotNull(((IPartClass)new ArduinoMegaPart()).CreateChip());
    }

    [Fact]
    public void A_rising_edge_on_pin_2_logs_the_address_data_and_R_W_driven_and_the_count_moves_on_by_one()
    {
        var rig = new Rig();
        Assert.Equal(0, rig.Count);

        rig.Put(0xFFFC, 0xEA, read: true);
        rig.Pulse();
        rig.Put(0x6000, 0x42, read: false);
        rig.Pulse();

        Assert.Equal(2, rig.Count);
        Assert.Equal((0xFFFC, 0xEA, 1), rig.Cycle(1));
        Assert.Equal((0x6000, 0x42, 0), rig.Cycle(2));
    }

    [Fact]
    public void Only_a_rising_edge_logs_a_cycle()
    {
        var rig = new Rig();
        rig.Put(0x1234, 0x56, read: true);

        rig.Bench.Drive(rig.Clock, NetValue.Strong1);
        rig.Bench.Advance(1000);
        rig.Put(0x4321, 0x65, read: false);
        rig.Bench.Advance(1000);
        rig.Bench.Drive(rig.Clock, NetValue.Strong0);
        rig.Bench.Advance(1000);

        Assert.Equal(1, rig.Count);
        Assert.Equal((0x1234, 0x56, 1), rig.Cycle(1));
    }

    [Fact]
    public void The_ring_keeps_the_last_cycles_and_the_count_goes_on_past_it()
    {
        var rig = new Rig();
        var cycles = ArduinoMega.RingLength + 5;
        for (var cycle = 1; cycle <= cycles; cycle++)
        {
            rig.Put(cycle, cycle & 0xFF, read: cycle % 2 == 0);
            rig.Pulse();
        }

        Assert.Equal(cycles, rig.Count);
        Assert.Equal((cycles, cycles & 0xFF, cycles % 2 == 0 ? 1 : 0), rig.Cycle(cycles));
        Assert.Equal((6, 6, 1), rig.Cycle(6));
    }

    [Fact]
    public void Without_GND_on_the_build_s_ground_every_line_reads_noise_drawn_from_the_seed_and_each_edge_still_counts()
    {
        (int, int, int)[] Run(ulong seed)
        {
            var rig = new Rig(seed, grounded: false);
            var cycles = new (int, int, int)[8];
            for (var k = 1; k <= cycles.Length; k++)
            {
                rig.Put(0xEAEA, 0xEA, read: true);
                rig.Pulse();
                cycles[k - 1] = rig.Cycle(k);
            }
            Assert.Equal(cycles.Length, rig.Count);
            return cycles;
        }

        var noise = Run(seed: 7);

        Assert.Equal(noise, Run(seed: 7));
        Assert.NotEqual(noise, Run(seed: 8));
        Assert.Contains(noise, cycle => cycle != (0xEAEA, 0xEA, 1));
        Assert.True(noise.Distinct().Count() > 1);
    }

    [Fact]
    public void A_floating_line_reads_noise_while_the_wired_ones_read_true()
    {
        var bench = new PartTestBench(seed: 3);
        var arduino = bench.Place(ArduinoMega.Data, new ArduinoMega());
        var (clock, ground, a0) = (bench.AddNet(), bench.AddNet(), bench.AddNet());
        bench.Connect(arduino, ArduinoMega.Clock, clock);
        bench.Connect(arduino, ArduinoMega.GroundPins[0], ground);
        bench.Connect(arduino, ArduinoMega.AddressPins[^1], a0);
        bench.Drive(ground, NetValue.Strong0);
        bench.Drive(a0, NetValue.Strong1);
        bench.Drive(clock, NetValue.Strong0);

        var addresses = new HashSet<int>();
        for (var k = 0; k < 16; k++)
        {
            bench.Drive(clock, NetValue.Strong1);
            bench.Advance(1000);
            bench.Drive(clock, NetValue.Strong0);
            var reading = bench.Reading(arduino);
            addresses.Add((int)reading[ArduinoMega.AddressOffset + k]);
        }

        Assert.All(addresses, address => Assert.Equal(1, address & 1));
        Assert.True(addresses.Count > 1);
    }

    [Fact]
    public void Its_reading_shows_each_pin_s_level_for_the_face_and_its_pins_drive_nothing()
    {
        var rig = new Rig();
        rig.Put(0x8001, 0x80, read: true);
        rig.Bench.Drive(rig.Clock, NetValue.Strong1);

        var levels = rig.Reading.Slice(ArduinoMega.LevelsOffset, ArduinoMega.PinCount).ToArray();
        Assert.Equal(1, levels[ArduinoMega.Clock - 1]);
        Assert.Equal(1, levels[ArduinoMega.ReadWrite - 1]);
        Assert.Equal(1, levels[22 - 1]);
        Assert.Equal(0, levels[24 - 1]);
        Assert.Equal(1, levels[52 - 1]);
        Assert.Equal(1, levels[39 - 1]);
        Assert.Equal(0, levels[53 - 1]);
        Assert.Equal(0, levels[ArduinoMega.GroundPins[0] - 1]);
        Assert.Equal(ArduinoMega.NotRead, levels[13 - 1]);

        var lone = new PartTestBench(seed: 1);
        var arduino = lone.Place(ArduinoMega.Data, new ArduinoMega());
        var nets = Enumerable.Range(1, ArduinoMega.PinCount).Select(pin =>
        {
            var net = lone.AddNet();
            lone.Connect(arduino, pin, net);
            return net;
        }).ToList();
        Assert.All(nets, net => Assert.Equal(NetValue.Z, lone.Read(net)));
    }

    [Fact]
    public void It_draws_its_pin_names_beside_its_headers_never_translated()
    {
        var painter = new RecordingPainter();
        ArduinoMega.Data.Drawing!.Draw(painter);

        var texts = painter.Calls.OfType<TextCall>().Select(call => call.Text).ToList();
        Assert.All(texts, text => Assert.False(text.IsKey));
        Assert.Contains(texts, text => text.Text == "52");
        Assert.Contains(texts, text => text.Text == "GND");
        Assert.Contains(texts, text => text.Text == "MEGA 2560");
    }
}
