using RetroComputer.Modding;
using RetroComputer.Modding.Testing;

namespace RetroComputer.Mods.Core.Tests;

/// <summary>The 8×1 LCD and its ST7066U controller on the part test bench.</summary>
public sealed class Lcd8x1Tests
{
    private const long Microsecond = 1000, Millisecond = 1_000_000;

    /// <summary>A bench with the LCD placed, powered, each of its pins on a net the rig drives or reads.</summary>
    private sealed class Rig
    {
        public Rig(ulong seed = 1, bool wireRs = true, bool wireRw = true, bool wireE = true, bool waitPowerUp = true)
        {
            Bench = new PartTestBench(seed, modelsSupplies: true);
            Lcd = Bench.Place(Lcd8x1.Data, new Lcd8x1());
            Vss = Wire(St7066U.Vss);
            Vdd = Wire(St7066U.Vdd);
            Rs = wireRs ? Wire(St7066U.Rs) : Bench.AddNet();
            Rw = wireRw ? Wire(St7066U.ReadWrite) : Bench.AddNet();
            E = wireE ? Wire(St7066U.Enable) : Bench.AddNet();
            Db = [.. Enumerable.Range(0, 8).Select(bit => Wire(St7066U.Db0 + bit))];
            PowerOn();
            Bench.Drive(E, NetValue.Strong0);
            Bench.Drive(Rs, NetValue.Strong0);
            Bench.Drive(Rw, NetValue.Strong0);
            if (waitPowerUp) Bench.Advance(St7066U.PowerUpNanoseconds + Microsecond);
        }

        public PartTestBench Bench { get; }
        public BenchPart Lcd { get; }
        public BenchNet Vss { get; }
        public BenchNet Vdd { get; }
        public BenchNet Rs { get; }
        public BenchNet Rw { get; }
        public BenchNet E { get; }
        public BenchNet[] Db { get; }

        /// <summary>Whether the rig talks in two nibbles on DB7–DB4.</summary>
        public bool FourBit { get; set; }

        public BenchNet Wire(int pin)
        {
            var net = Bench.AddNet();
            Bench.Connect(Lcd, pin, net);
            return net;
        }

        public void PowerOn()
        {
            Bench.Drive(Vss, NetValue.Strong0);
            Bench.Drive(Vdd, NetValue.Strong1);
        }

        public void PowerOff() => Bench.Drive(Vdd, NetValue.Strong0);

        private static NetValue Level(bool high) => high ? NetValue.Strong1 : NetValue.Strong0;

        /// <summary>One pulse of E with R/W low, the byte on DB0–DB7 and RS as given, then the pins left as they are.</summary>
        public void Pulse(bool rs, int bits)
        {
            Set(Rs, Level(rs));
            Set(Rw, NetValue.Strong0);
            for (var bit = 0; bit < 8; bit++)
                Bench.Drive(Db[bit], Level((bits >> bit & 1) != 0));
            Set(E, NetValue.Strong1);
            Bench.Advance(Microsecond);
            Set(E, NetValue.Strong0);
            Bench.Advance(Microsecond);
        }

        private void Set(BenchNet net, NetValue value) => Bench.Drive(net, value);

        /// <summary>Writes a byte as the mode says, with no wait; the nibbles high first in 4-bit mode.</summary>
        public void Send(bool rs, int value)
        {
            if (FourBit)
            {
                Pulse(rs, value & 0xF0);
                Pulse(rs, value << 4 & 0xF0);
            }
            else
            {
                Pulse(rs, value);
            }
        }

        /// <summary>Writes an instruction, then waits until it is surely done.</summary>
        public void Instruction(int value, long wait = 2 * Millisecond)
        {
            Send(rs: false, value);
            Bench.Advance(wait);
        }

        public void Data(int value)
        {
            Send(rs: true, value);
            Bench.Advance(50 * Microsecond);
        }

        /// <summary>Releases the data lines, so that the LCD alone drives them, and returns what a read of the bus gives.</summary>
        public int Read(bool rs)
        {
            foreach (var net in Db)
                Bench.Drive(net, NetValue.Z);
            Set(Rs, Level(rs));
            Set(Rw, NetValue.Strong1);
            var value = 0;
            for (var pulse = 0; pulse < (FourBit ? 2 : 1); pulse++)
            {
                Set(E, NetValue.Strong1);
                Bench.Advance(Microsecond);
                var bits = 0;
                for (var bit = 0; bit < 8; bit++)
                    bits |= (Bench.Read(Db[bit]).IsHigh() ? 1 : 0) << bit;
                value = FourBit ? (pulse == 0 ? bits & 0xF0 : value | bits >> 4) : bits;
                Set(E, NetValue.Strong0);
                Bench.Advance(Microsecond);
            }
            Set(Rw, NetValue.Strong0);
            return value;
        }

        public bool Busy => (Read(rs: false) & 0x80) != 0;
        public int Counter => Read(rs: false) & 0x7F;

        public ReadOnlySpan<double> Reading => Bench.Reading(Lcd);

        public string Text
        {
            get
            {
                var chars = new char[8];
                var reading = Reading;
                for (var cell = 0; cell < 8; cell++)
                    chars[cell] = (char)reading[cell];
                return new string(chars);
            }
        }

        public bool DisplayOn => Reading[8] == 1;

        /// <summary>The cursor: its cell, then underline and blink.</summary>
        public (int Cell, int Underline, int Blink) Cursor
        {
            get
            {
                var reading = Reading;
                var at = Lcd8x1.Reading.Offset("cursor");
                return ((int)reading[at], (int)reading[at + 1], (int)reading[at + 2]);
            }
        }

        public int Lines => (int)Reading[Lcd8x1.Reading.Offset("lines")];

        public int Dots(int cell, int row) => (int)Reading[Lcd8x1.Reading.Offset("dots") + cell * 8 + row];

        /// <summary>The 8-bit initialisation the explanation teaches, then "H".</summary>
        public void InitialiseAndWriteH()
        {
            Instruction(0x30);
            Instruction(0x0E);
            Instruction(0x06);
            Instruction(0x01);
            Data('H');
        }

        /// <summary>The switch to 4 bits: one pulse of 0010 on DB7–DB4 in 8-bit mode, then the rig speaks in nibbles.</summary>
        public void SwitchToFourBits()
        {
            Pulse(rs: false, 0x20);
            Bench.Advance(2 * Millisecond);
            FourBit = true;
        }
    }

    public static TheoryData<bool> Modes => new() { false, true };

    [Fact]
    public void E_declares_the_thresholds_it_acts_on()
    {
        Assert.Equal(new EdgeThresholds(0.6, 2.2), Lcd8x1.Data.Pins[St7066U.Enable - 1].Edge);
        Assert.Equal(new EdgeThresholds(0.6, 2.2), Lcd8x2.Data.Pins[St7066U.Enable - 1].Edge);
    }

    [Fact]
    public void A_false_pulse_on_E_takes_the_byte_on_the_pins_as_an_instruction()
    {
        var rig = new Rig();
        rig.InitialiseAndWriteH();
        rig.Bench.Drive(rig.Rs, NetValue.Strong0);
        for (var bit = 0; bit < 8; bit++)
            rig.Bench.Drive(rig.Db[bit], NetValue.Strong1);   // $FF: set the DDRAM address to $7F

        rig.Bench.FalsePulse(rig.Lcd, St7066U.Enable);
        rig.Bench.Advance(Millisecond);

        Assert.Equal((0x7F, -1), (rig.Counter, rig.Cursor.Cell));
        Assert.Equal("H       ", rig.Text);
    }

    [Fact]
    public void A_false_pulse_on_E_while_the_program_reads_the_busy_flag_does_no_harm()
    {
        var rig = new Rig();
        rig.InitialiseAndWriteH();
        foreach (var net in rig.Db)
            rig.Bench.Drive(net, NetValue.Z);
        rig.Bench.Drive(rig.Rs, NetValue.Strong0);
        rig.Bench.Drive(rig.Rw, NetValue.Strong1);

        rig.Bench.FalsePulse(rig.Lcd, St7066U.Enable);
        rig.Bench.Drive(rig.Rw, NetValue.Strong0);

        Assert.Equal((1, "H       "), (rig.Counter, rig.Text));
    }

    [Fact]
    public void A_false_pulse_on_another_pin_does_nothing()
    {
        var rig = new Rig();
        rig.InitialiseAndWriteH();
        for (var bit = 0; bit < 8; bit++)
            rig.Bench.Drive(rig.Db[bit], NetValue.Strong1);

        rig.Bench.FalsePulse(rig.Lcd, St7066U.Rs);
        rig.Bench.Advance(Millisecond);

        Assert.Equal(1, rig.Counter);
    }

    private static Rig Started(bool fourBit)
    {
        var rig = new Rig();
        if (fourBit) rig.SwitchToFourBits();
        return rig;
    }

    [Fact]
    public void It_is_a_part_off_the_breadboard_with_a_2x7_header_in_the_order_of_the_data_sheet_at_8_50()
    {
        var data = Lcd8x1.Data;

        Assert.Equal(("core.lcd-8x1", "core.part.lcd-8x1", new Money(850)), (data.Id, data.NameKey, data.Price));
        Assert.False(data.IsEquipment);
        Assert.Equal(["VSS", "VDD", "V0", "RS", "R/W", "E", "DB0", "DB1", "DB2", "DB3", "DB4", "DB5", "DB6", "DB7"], data.Pins.Select(pin => pin.Name));
        Assert.Equal((PinKind.Ground, PinKind.Power, PinKind.Analog), (data.Pins[0].Kind, data.Pins[1].Kind, data.Pins[2].Kind));
        var board = Assert.IsType<HeaderPackage>(data.Package);
        Assert.Equal(board.PinOffset(1) + new PaintPoint(100, 0), board.PinOffset(2));
        Assert.Equal(board.PinOffset(1) + new PaintPoint(0, 100), board.PinOffset(3));
        Assert.Equal(
            ["chars", "on", "dots", "cursor", "lines", "contrast"],
            data.Reading!.Fields.Select(field => field.Id));
        Assert.NotNull(((IPartClass)new Lcd8x1Part()).CreateChip());
    }

    [Fact]
    public void Powered_up_it_is_cleared_with_one_line_and_the_display_cursor_and_blink_off()
    {
        var rig = new Rig();

        Assert.Equal("        ", rig.Text);
        Assert.False(rig.DisplayOn);
        Assert.Equal((0, 0, 0), rig.Cursor);
        Assert.Equal(1, rig.Lines);
        Assert.Equal(0, rig.Counter);
        Assert.False(rig.Busy);
    }

    [Fact]
    public void A_write_in_the_first_40_ms_is_lost_without_a_message()
    {
        var rig = new Rig(waitPowerUp: false);
        rig.Bench.Advance(39 * Millisecond);

        Assert.True(rig.Busy);
        rig.Data('X');
        rig.Instruction(0x0F, wait: 0);
        Assert.Equal("        ", rig.Text);
        Assert.False(rig.DisplayOn);

        rig.Bench.Advance(2 * Millisecond);
        Assert.False(rig.Busy);
        rig.Data('X');
        Assert.Equal('X', rig.Text[0]);
    }

    [Fact]
    public void The_initialisation_the_explanation_teaches_shows_H_with_the_cursor_after_it()
    {
        var rig = new Rig();

        rig.InitialiseAndWriteH();

        Assert.Equal("H       ", rig.Text);
        Assert.True(rig.DisplayOn);
        Assert.Equal((1, 1, 0), rig.Cursor);
        Assert.Equal(1, rig.Counter);
    }

    [Fact]
    public void A_write_too_early_is_lost_and_the_busy_flag_falls_at_the_instant_wanted()
    {
        var rig = new Rig();
        rig.Instruction(0x0C);

        // The pulse's falling edge accepts the instruction; the controller is busy for 37 µs from then.
        rig.Pulse(rs: false, 0x0E);
        rig.Bench.Advance(10 * Microsecond);
        rig.Pulse(rs: true, 'A');
        Assert.Equal(" ", rig.Text[..1]);
        Assert.Equal(0, rig.Counter);

        rig.Instruction(0x01);
        rig.Pulse(rs: false, 0x80);
        // 1 µs already passed after the edge; read nothing yet.
        rig.Bench.Advance(St7066U.InstructionNanoseconds - Microsecond - 1);
        Assert.Equal(1, Probe(rig));
        rig.Bench.Advance(1);
        Assert.Equal(0, Probe(rig));
    }

    /// <summary>The busy flag as the bench reads it at this very instant: E high for no time at all.</summary>
    private static int Probe(Rig rig)
    {
        foreach (var net in rig.Db)
            rig.Bench.Drive(net, NetValue.Z);
        rig.Bench.Drive(rig.Rs!, NetValue.Strong0);
        rig.Bench.Drive(rig.Rw!, NetValue.Strong1);
        rig.Bench.Drive(rig.E!, NetValue.Strong1);
        var busy = rig.Bench.Read(rig.Db[7]).IsHigh() ? 1 : 0;
        rig.Bench.Drive(rig.E!, NetValue.Strong0);
        rig.Bench.Drive(rig.Rw!, NetValue.Strong0);
        return busy;
    }

    [Fact]
    public void Clear_and_home_take_1_52_ms_and_the_other_instructions_37_us()
    {
        var rig = new Rig();
        rig.InitialiseAndWriteH();

        rig.Pulse(rs: false, 0x02);
        rig.Bench.Advance(St7066U.ClearNanoseconds - Microsecond - 1);
        Assert.Equal(1, Probe(rig));
        rig.Bench.Advance(1);
        Assert.Equal(0, Probe(rig));

        rig.Pulse(rs: false, 0x01);
        rig.Bench.Advance(St7066U.ClearNanoseconds - Microsecond - 1);
        Assert.Equal(1, Probe(rig));
        rig.Bench.Advance(1);
        Assert.Equal(0, Probe(rig));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public void Clear_blanks_the_memory_homes_the_counter_and_sets_increment(bool fourBit)
    {
        var rig = Started(fourBit);
        rig.Instruction(0x0E);
        rig.Instruction(0x04);
        rig.Data('A');
        rig.Data('B');

        rig.Instruction(0x01);

        Assert.Equal("        ", rig.Text);
        Assert.Equal(0, rig.Counter);
        rig.Data('C');
        rig.Data('D');
        Assert.Equal("CD", rig.Text[..2]);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public void Home_returns_the_counter_and_the_window_and_keeps_the_text(bool fourBit)
    {
        var rig = Started(fourBit);
        rig.Data('A');
        rig.Data('B');
        rig.Instruction(0x18);

        rig.Instruction(0x02);

        Assert.Equal("AB", rig.Text[..2]);
        Assert.Equal(0, rig.Counter);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public void Entry_mode_sets_the_direction_of_the_counter_and_whether_a_write_shifts_the_display(bool fourBit)
    {
        var rig = Started(fourBit);

        rig.Instruction(0x04);
        rig.Instruction(0x80 | 3);
        rig.Data('A');
        rig.Data('B');
        Assert.Equal(1, rig.Counter);

        // S = 1 with I/D = 1: the display shifts left as it is written.
        rig.Instruction(0x01);
        rig.Instruction(0x07);
        rig.Data('A');
        rig.Data('B');
        Assert.Equal(2, rig.Counter);
        Assert.Equal("        ", rig.Text);

        // The window moved by two: A, B at memory 0 and 1 are out of it.
        rig.Instruction(0x02);
        Assert.Equal("AB", rig.Text[..2]);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public void Display_control_turns_the_display_the_cursor_and_the_blink_on_and_off_and_keeps_the_text(bool fourBit)
    {
        var rig = Started(fourBit);
        rig.Data('H');

        rig.Instruction(0x0F);
        Assert.True(rig.DisplayOn);
        Assert.Equal((1, 1, 1), rig.Cursor);

        rig.Instruction(0x08);
        Assert.False(rig.DisplayOn);
        Assert.Equal((1, 0, 0), rig.Cursor);
        Assert.Equal('H', rig.Text[0]);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public void The_cursor_moves_by_instruction_without_touching_the_text_and_the_display_shifts_by_instruction(bool fourBit)
    {
        var rig = Started(fourBit);
        rig.Data('A');
        rig.Data('B');
        rig.Data('C');

        rig.Instruction(0x10);
        Assert.Equal(2, rig.Counter);
        rig.Instruction(0x14);
        rig.Instruction(0x14);
        Assert.Equal(4, rig.Counter);
        Assert.Equal("ABC", rig.Text[..3]);

        // $18 shifts the display left: the window starts one character further on.
        rig.Instruction(0x18);
        Assert.Equal("BC ", rig.Text[..3]);
        Assert.Equal(4, rig.Counter);
        Assert.Equal(3, rig.Cursor.Cell);
        rig.Instruction(0x1C);
        rig.Instruction(0x1C);
        Assert.Equal(" ABC", rig.Text[..4]);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public void Function_set_chooses_the_lines_and_accepts_the_tall_font(bool fourBit)
    {
        var rig = Started(fourBit);
        Assert.Equal(1, rig.Lines);

        rig.Instruction(fourBit ? 0x2C : 0x3C);
        Assert.Equal(2, rig.Lines);

        rig.Instruction(fourBit ? 0x24 : 0x34);
        Assert.Equal(1, rig.Lines);
        // 5x11 is drawn as 5x8: the same cell.
        rig.Data('A');
        Assert.Equal(0x0E, rig.Dots(0, 0));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public void CGRAM_is_written_and_read_by_address_and_a_user_character_is_drawn_from_it(bool fourBit)
    {
        var rig = Started(fourBit);

        rig.Instruction(0x40 | 8);
        for (var row = 0; row < 8; row++)
            rig.Data(0xE0 | (1 << (row % 5)));
        rig.Instruction(0x80);
        rig.Data(1);

        Assert.Equal(1, rig.Text[0]);
        Assert.Equal([1, 2, 4, 8, 16, 1, 2, 4], Enumerable.Range(0, 8).Select(row => rig.Dots(0, row)));
        rig.Instruction(0x40 | 8);
        Assert.Equal(0x01, rig.Read(rs: true));
        Assert.Equal(9, rig.Counter);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public void DDRAM_is_read_back_after_an_address_and_the_counter_follows_the_read(bool fourBit)
    {
        var rig = Started(fourBit);
        rig.Data('O');
        rig.Data('K');
        rig.Instruction(0x80);

        Assert.Equal('O', rig.Read(rs: true));
        Assert.Equal(1, rig.Counter);
        rig.Bench.Advance(St7066U.InstructionNanoseconds);
        Assert.Equal('K', rig.Read(rs: true));
    }

    [Fact]
    public void The_busy_flag_and_the_address_counter_read_together_and_a_read_of_memory_while_busy_gives_FF()
    {
        var rig = new Rig();
        rig.Data('Z');
        rig.Instruction(0x80 | 0x45, wait: 2 * Millisecond);

        Assert.Equal(0x45, rig.Read(rs: false));
        rig.Pulse(rs: false, 0x01);
        Assert.Equal(0x80, rig.Read(rs: false) & 0x80);
        Assert.Equal(0xFF, rig.Read(rs: true));
    }

    [Fact]
    public void Display_shift_by_instruction_comes_back_after_80_shifts_or_40_in_two_line_mode()
    {
        var rig = new Rig();
        rig.Data('A');

        // $18 moves the window one character on along the memory: A leaves it at the first shift and is back after 80.
        rig.Instruction(0x18, wait: 50 * Microsecond);
        Assert.Equal(' ', rig.Text[0]);
        for (var shift = 2; shift <= 79; shift++)
            rig.Instruction(0x18, wait: 50 * Microsecond);
        Assert.Equal('A', rig.Text[1]);
        rig.Instruction(0x18, wait: 50 * Microsecond);
        Assert.Equal('A', rig.Text[0]);

        rig.Instruction(0x38);
        for (var shift = 1; shift <= 39; shift++)
            rig.Instruction(0x18, wait: 50 * Microsecond);
        Assert.Equal('A', rig.Text[1]);
        rig.Instruction(0x18, wait: 50 * Microsecond);
        Assert.Equal('A', rig.Text[0]);
    }

    [Fact]
    public void Writing_with_S_set_scrolls_the_message_past_the_window()
    {
        var rig = new Rig();
        rig.Instruction(0x0C);
        rig.Instruction(0x07);

        foreach (var c in "Hello, world!")
            rig.Data(c);

        // 13 characters, the window moved by 13: it shows what lies after "Hello, world!".
        Assert.Equal("        ", rig.Text);
        rig.Instruction(0x1C);
        Assert.Equal("!       ", rig.Text);
    }

    [Theory]
    [InlineData(0x06, 0x27, 0x40)]
    [InlineData(0x06, 0x67, 0x00)]
    [InlineData(0x04, 0x40, 0x27)]
    [InlineData(0x04, 0x00, 0x67)]
    public void In_two_line_mode_a_write_at_the_end_of_a_line_takes_the_counter_to_the_other_line(int entryMode, int from, int to)
    {
        var rig = new Rig();
        rig.Instruction(0x38);
        rig.Instruction(entryMode);
        rig.Instruction(0x80 | from);

        rig.Data('B');

        Assert.Equal(to, rig.Counter);
    }

    [Theory]
    [InlineData(0x14, 0x27, 0x40)]
    [InlineData(0x14, 0x67, 0x00)]
    [InlineData(0x10, 0x40, 0x27)]
    [InlineData(0x10, 0x00, 0x67)]
    public void In_two_line_mode_a_cursor_move_past_the_end_of_a_line_goes_to_the_other_line(int move, int from, int to)
    {
        var rig = new Rig();
        rig.Instruction(0x38);
        rig.Instruction(0x80 | from);

        rig.Instruction(move);

        Assert.Equal(to, rig.Counter);
    }

    [Theory]
    [InlineData(0x06, 0x4F, 0x00)]
    [InlineData(0x04, 0x00, 0x4F)]
    [InlineData(0x06, 0x27, 0x28)]
    [InlineData(0x04, 0x40, 0x3F)]
    public void In_one_line_mode_the_counter_runs_through_the_80_characters(int entryMode, int from, int to)
    {
        var rig = new Rig();
        rig.Instruction(entryMode);
        rig.Instruction(0x80 | from);

        rig.Data('A');

        Assert.Equal(to, rig.Counter);
    }

    [Fact]
    public void Cutting_VDD_erases_the_text_and_power_up_starts_again()
    {
        var rig = new Rig();
        rig.InitialiseAndWriteH();

        rig.PowerOff();
        rig.Bench.Advance(Millisecond);
        rig.PowerOn();
        rig.Bench.Advance(Microsecond);
        Assert.Equal("        ", rig.Text);
        Assert.False(rig.DisplayOn);
        Assert.True(rig.Busy);
        rig.Bench.Advance(St7066U.PowerUpNanoseconds);
        Assert.False(rig.Busy);
    }

    [Fact]
    public void Nothing_that_happens_on_the_other_pins_changes_the_text_while_E_stays_low()
    {
        var rig = new Rig();
        rig.InitialiseAndWriteH();

        foreach (var net in rig.Db)
            rig.Bench.Drive(net, NetValue.Z);
        rig.Bench.Drive(rig.Rs!, NetValue.Z);
        rig.Bench.Drive(rig.Rw!, NetValue.Z);
        rig.Bench.Advance(Millisecond);

        Assert.Equal("H       ", rig.Text);
    }

    [Fact]
    public void RS_left_unwired_reads_1_so_the_instructions_become_characters()
    {
        var rig = new Rig(wireRs: false);

        rig.Instruction(0x30);
        rig.Instruction(0x0E);

        Assert.Equal(0x30, rig.Text[0]);
        Assert.Equal(0x0E, rig.Text[1]);
        Assert.False(rig.DisplayOn);
    }

    [Fact]
    public void R_W_left_unwired_reads_1_so_nothing_is_taken()
    {
        var rig = new Rig(wireRw: false);

        rig.Instruction(0x0E);
        rig.Data('H');

        Assert.Equal("        ", rig.Text);
        Assert.False(rig.DisplayOn);
    }

    [Fact]
    public void E_left_unwired_is_pulled_to_0_and_nothing_happens()
    {
        var rig = new Rig(wireE: false);

        rig.Instruction(0x0E);
        rig.Data('H');

        Assert.Equal("        ", rig.Text);
        Assert.False(rig.DisplayOn);
    }

    [Fact]
    public void X_on_E_is_not_an_edge()
    {
        var rig = new Rig();
        rig.Bench.Drive(rig.Db[0], NetValue.Strong1);
        rig.Bench.Drive(rig.Rs!, NetValue.Strong1);

        rig.Bench.Drive(rig.E!, NetValue.X);
        rig.Bench.Advance(Microsecond);
        rig.Bench.Drive(rig.E!, NetValue.Strong0);
        rig.Bench.Advance(Microsecond);
        rig.Bench.Drive(rig.E!, NetValue.Strong1);
        rig.Bench.Drive(rig.E!, NetValue.X);
        rig.Bench.Advance(Microsecond);

        Assert.Equal("        ", rig.Text);
    }

    [Fact]
    public void X_on_a_data_line_gives_a_bit_drawn_from_the_seed_the_same_for_the_same_seed()
    {
        string Written(ulong seed)
        {
            var rig = new Rig(seed);
            rig.Bench.Drive(rig.Rs!, NetValue.Strong1);
            for (var bit = 0; bit < 8; bit++)
                rig.Bench.Drive(rig.Db[bit], NetValue.X);
            for (var i = 0; i < 8; i++)
            {
                rig.Bench.Drive(rig.E!, NetValue.Strong1);
                rig.Bench.Advance(Microsecond);
                rig.Bench.Drive(rig.E!, NetValue.Strong0);
                rig.Bench.Advance(50 * Microsecond);
            }
            return string.Join(",", Enumerable.Range(0, 8).Select(cell => rig.Reading[cell]));
        }

        Assert.Equal(Written(7), Written(7));
        Assert.NotEqual(Written(7), Written(8));
    }

    [Fact]
    public void The_CGRAM_comes_from_the_seed_and_the_same_seed_gives_the_same_reading()
    {
        double[] Dots(ulong seed)
        {
            var rig = new Rig(seed);
            rig.Instruction(0x0C);
            rig.Instruction(0x80);
            rig.Data(0);
            var reading = rig.Reading;
            return [.. reading[Lcd8x1.Reading.Offset("dots")..][..8]];
        }

        Assert.Equal(Dots(3), Dots(3));
        Assert.NotEqual(Dots(3), Dots(4));
        Assert.All(Dots(3), row => Assert.InRange(row, 0, 31));
    }

    [Fact]
    public void The_character_ROM_gives_H_its_five_by_seven_dots()
    {
        var rig = new Rig();
        rig.Data('H');

        Assert.Equal([0x11, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11, 0], Enumerable.Range(0, 8).Select(row => rig.Dots(0, row)));
    }

    [Fact]
    public void The_four_bit_initialisation_by_nibbles_ends_in_four_bit_mode()
    {
        var rig = new Rig();
        // As with DB0–DB3 left in the air: $3 three times, then $2.
        foreach (var nibble in new[] { 0x30, 0x30, 0x30 })
        {
            rig.Pulse(rs: false, nibble);
            rig.Bench.Advance(5 * Millisecond);
        }
        rig.Pulse(rs: false, 0x20);
        rig.Bench.Advance(Millisecond);
        rig.FourBit = true;

        rig.Instruction(0x20);
        rig.Instruction(0x0C);
        rig.Instruction(0x06);
        rig.Instruction(0x01);
        rig.Data('H');

        Assert.Equal("H", rig.Text[..1]);
        Assert.True(rig.DisplayOn);
        Assert.Equal(1, rig.Lines);
    }
}
