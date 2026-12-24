using RetroComputer.Modding;
using RetroComputer.Modding.Testing;

namespace RetroComputer.Mods.Core.Tests;

/// <summary>The 8×2 LCD on the part test bench: its two rows, and its backlight with and without a resistor.</summary>
public sealed class Lcd8x2Tests
{
    private const long Microsecond = 1000, Millisecond = 1_000_000;

    /// <summary>A bench with the LCD placed and powered, its connector's pins on nets the rig drives.</summary>
    private sealed class Rig
    {
        public Rig()
        {
            Bench = new PartTestBench(seed: 1, modelsSupplies: true);
            Lcd = Bench.Place(Lcd8x2.Data, new Lcd8x2());
            Vss = Wire(St7066U.Vss);
            Vdd = Wire(St7066U.Vdd);
            Rs = Wire(St7066U.Rs);
            Rw = Wire(St7066U.ReadWrite);
            E = Wire(St7066U.Enable);
            Db = [.. Enumerable.Range(0, 8).Select(bit => Wire(St7066U.Db0 + bit))];
            Bench.Drive(Vss, NetValue.Strong0);
            Bench.Drive(Vdd, NetValue.Strong1);
            Bench.Drive(E, NetValue.Strong0);
            Bench.Drive(Rs, NetValue.Strong0);
            Bench.Drive(Rw, NetValue.Strong0);
            Bench.Advance(St7066U.PowerUpNanoseconds + Microsecond);
        }

        public PartTestBench Bench { get; }
        public BenchPart Lcd { get; }
        public BenchNet Vss { get; }
        public BenchNet Vdd { get; }
        public BenchNet Rs { get; }
        public BenchNet Rw { get; }
        public BenchNet E { get; }
        public BenchNet[] Db { get; }

        public BenchNet Wire(int pin)
        {
            var net = Bench.AddNet();
            Bench.Connect(Lcd, pin, net);
            return net;
        }

        private void Send(bool rs, int value)
        {
            Bench.Drive(Rs, rs ? NetValue.Strong1 : NetValue.Strong0);
            for (var bit = 0; bit < 8; bit++)
                Bench.Drive(Db[bit], (value >> bit & 1) != 0 ? NetValue.Strong1 : NetValue.Strong0);
            Bench.Drive(E, NetValue.Strong1);
            Bench.Advance(Microsecond);
            Bench.Drive(E, NetValue.Strong0);
            Bench.Advance(2 * Millisecond);
        }

        public void Instruction(int value) => Send(rs: false, value);

        public void Write(string text)
        {
            foreach (var character in text)
                Send(rs: true, character);
        }

        public string Row(int row)
        {
            var chars = new char[Lcd8x2.Columns];
            var reading = Bench.Reading(Lcd);
            for (var cell = 0; cell < chars.Length; cell++)
                chars[cell] = (char)reading[row * Lcd8x2.Columns + cell];
            return new string(chars);
        }
    }

    [Fact]
    public void Two_lines_are_set_by_38_and_C0_places_what_follows_on_the_second_row()
    {
        var rig = new Rig();

        rig.Instruction(0x38);
        rig.Instruction(0x0C);
        rig.Write("Hello,");
        rig.Instruction(0xC0);
        rig.Write("world!");

        Assert.Equal("Hello,  ", rig.Row(0));
        Assert.Equal("world!  ", rig.Row(1));
        Assert.Equal(2, rig.Bench.Reading(rig.Lcd)[Lcd8x2.Reading.Offset("lines")]);
    }

    [Fact]
    public void The_41st_character_written_from_00_in_two_line_mode_starts_the_second_row()
    {
        var rig = new Rig();
        rig.Instruction(0x38);
        rig.Instruction(0x0C);

        rig.Write(new string('a', 40) + "b");

        Assert.Equal("aaaaaaaa", rig.Row(0));
        Assert.Equal("b       ", rig.Row(1));
    }

    [Fact]
    public void With_30_the_second_row_stays_empty()
    {
        var rig = new Rig();

        rig.Instruction(0x30);
        rig.Instruction(0x0C);
        rig.Write("Hello,");
        rig.Instruction(0xC0);
        rig.Write("world!");

        Assert.Equal("Hello,  ", rig.Row(0));
        Assert.Equal("        ", rig.Row(1));
        Assert.Equal(1, rig.Bench.Reading(rig.Lcd)[Lcd8x2.Reading.Offset("lines")]);
    }

    [Fact]
    public void The_pins_of_the_connector_are_the_8x1_s_so_a_program_for_the_8x1_runs_on_the_same_wires()
    {
        Assert.Equal(Lcd8x1.Data.Pins, Lcd8x2.Data.Pins.Take(14));
        Assert.Equal(("A", "K"), (Lcd8x2.Data.Pins[14].Name, Lcd8x2.Data.Pins[15].Name));
        Assert.Equal(2283, Lcd8x2.Board.WidthMils);
        Assert.Equal(1260, Lcd8x2.Board.HeightMils);
    }

    [Fact]
    public void A_program_for_the_8x1_writes_its_first_row_and_the_window_shifts_as_one_line_does()
    {
        var rig = new Rig();

        rig.Instruction(0x30);
        rig.Instruction(0x06);
        rig.Instruction(0x0C);
        rig.Write("Hello, world!");
        rig.Instruction(0x18);

        Assert.Equal("ello, wo", rig.Row(0));
        Assert.Equal("        ", rig.Row(1));
    }

    /// <summary>The LCD's backlight from 5 V to the ground through a resistor of the given part, if any.</summary>
    private static (PartTestBench Bench, BenchPart Lcd) BacklightWith(PartData? resistor)
    {
        var rig = new Rig();
        var (supply, ground) = (rig.Bench.AddNet(), rig.Bench.AddNet());
        rig.Bench.Drive(supply, NetValue.Strong1);
        rig.Bench.Drive(ground, NetValue.Strong0);
        rig.Bench.Connect(rig.Lcd, Lcd8x2.Cathode, ground);
        if (resistor is null)
        {
            rig.Bench.Connect(rig.Lcd, Lcd8x2.Anode, supply);
        }
        else
        {
            var middle = rig.Bench.AddNet();
            var part = rig.Bench.Place(resistor, null);
            rig.Bench.Connect(part, 1, supply);
            rig.Bench.Connect(part, 2, middle);
            rig.Bench.Connect(rig.Lcd, Lcd8x2.Anode, middle);
        }
        rig.Bench.Advance(Millisecond);
        return (rig.Bench, rig.Lcd);
    }

    [Fact]
    public void The_backlight_takes_about_60_mA_with_15_ohms()
    {
        var (bench, lcd) = BacklightWith(Resistor15.Data);

        Assert.Equal(0.060, bench.Current(lcd, Lcd8x2.Backlight), 0.002);
        Assert.Equal(1, bench.Visual(lcd, "backlight"), 0.03);
        Assert.False(bench.IsBurnt(lcd, Lcd8x2.Backlight));
    }

    [Fact]
    public void The_backlight_takes_about_5_mA_with_220_ohms_and_shines_faintly()
    {
        var (bench, lcd) = BacklightWith(Resistor220.Data);

        Assert.Equal(0.005, bench.Current(lcd, Lcd8x2.Backlight), 0.0005);
        Assert.InRange(bench.Visual(lcd, "backlight"), 0.05, 0.12);
    }

    [Fact]
    public void The_backlight_takes_nothing_the_wrong_way_round_and_nothing_with_a_lead_in_the_air()
    {
        var rig = new Rig();
        var (supply, ground) = (rig.Bench.AddNet(), rig.Bench.AddNet());
        rig.Bench.Drive(supply, NetValue.Strong1);
        rig.Bench.Drive(ground, NetValue.Strong0);
        rig.Bench.Connect(rig.Lcd, Lcd8x2.Anode, ground);
        rig.Bench.Connect(rig.Lcd, Lcd8x2.Cathode, supply);
        rig.Bench.Advance(Millisecond);

        Assert.Equal(0, rig.Bench.Current(rig.Lcd, Lcd8x2.Backlight));
        Assert.Equal(0, rig.Bench.Visual(rig.Lcd, "backlight"));

        // With K in the air, even A at 5 V lets nothing through.
        var open = new Rig();
        var other = open.Bench.AddNet();
        open.Bench.Drive(other, NetValue.Strong1);
        open.Bench.Connect(open.Lcd, Lcd8x2.Anode, other);
        open.Bench.Advance(Millisecond);
        Assert.Equal(0, open.Bench.Current(open.Lcd, Lcd8x2.Backlight));
    }

    [Fact]
    public void Straight_between_5_V_and_the_ground_it_takes_240_mA_and_burns_out_after_0_point_6_seconds()
    {
        var (bench, lcd) = BacklightWith(null);

        Assert.Equal(0.240, bench.Current(lcd, Lcd8x2.Backlight), 0.002);
        bench.Advance(500 * Millisecond);
        Assert.False(bench.IsBurnt(lcd, Lcd8x2.Backlight));
        Assert.InRange(bench.Overload(lcd, Lcd8x2.Backlight), 0.8, 0.85);

        bench.Advance(90 * Millisecond);
        Assert.False(bench.IsBurnt(lcd, Lcd8x2.Backlight));
        bench.Advance(20 * Millisecond);
        Assert.True(bench.IsBurnt(lcd, Lcd8x2.Backlight));
        Assert.Equal(0, bench.Current(lcd, Lcd8x2.Backlight));
        Assert.Equal(0, bench.Visual(lcd, "backlight"));
    }

    [Fact]
    public void Burnt_out_the_LCD_keeps_its_text_and_goes_on_obeying()
    {
        var rig = new Rig();
        var (supply, ground) = (rig.Bench.AddNet(), rig.Bench.AddNet());
        rig.Bench.Drive(supply, NetValue.Strong1);
        rig.Bench.Drive(ground, NetValue.Strong0);
        rig.Bench.Connect(rig.Lcd, Lcd8x2.Anode, supply);
        rig.Bench.Connect(rig.Lcd, Lcd8x2.Cathode, ground);
        rig.Instruction(0x38);
        rig.Instruction(0x0C);
        rig.Write("Hello,");

        rig.Bench.Advance(700 * Millisecond);
        Assert.True(rig.Bench.IsBurnt(rig.Lcd, Lcd8x2.Backlight));
        Assert.True(rig.Bench.IsPowered(rig.Lcd));
        Assert.Equal("Hello,  ", rig.Row(0));

        rig.Instruction(0xC0);
        rig.Write("world!");
        Assert.Equal("world!  ", rig.Row(1));
        Assert.Equal(1, rig.Bench.Reading(rig.Lcd)[Lcd8x2.Reading.Offset("on")]);
    }
}
