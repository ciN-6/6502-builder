using RetroComputer.Modding;
using RetroComputer.Modding.Testing;

namespace RetroComputer.Mods.Core.Tests;

/// <summary>
/// The 65C22 on the part test bench: ports B and A, their data direction registers, the chip selects, PHI2 and RESB.
/// Registers 4 to 15 wait for their milestones.
/// </summary>
public sealed class W65C22Tests
{
    [Fact]
    public void The_65C22_is_a_wide_40_pin_DIP_with_the_W65C22S_pinout()
    {
        var data = W65C22.Data;

        Assert.Equal("core.w65c22", data.Id);
        Assert.Equal("core.part.w65c22", data.NameKey);
        Assert.Equal(new DipPackage(40, DipWidth.Wide), data.Package);
        Assert.Equal(
            [
                "VSS", "PA0", "PA1", "PA2", "PA3", "PA4", "PA5", "PA6", "PA7",
                "PB0", "PB1", "PB2", "PB3", "PB4", "PB5", "PB6", "PB7", "CB1", "CB2", "VDD",
                "IRQB", "R/WB", "CS2B", "CS1", "PHI2", "D7", "D6", "D5", "D4", "D3", "D2", "D1", "D0",
                "RESB", "RS3", "RS2", "RS1", "RS0", "CA2", "CA1",
            ],
            data.Pins.Select(pin => pin.Name));
        Assert.Equal(PinKind.Ground, data.Pins[W65C22.Vss - 1].Kind);
        Assert.Equal(PinKind.Power, data.Pins[W65C22.Vdd - 1].Kind);
        Assert.Equal(PinKind.OpenDrain, data.Pins[W65C22.Irqb - 1].Kind);
        for (var bit = 0; bit < 8; bit++)
        {
            Assert.Equal($"PA{bit}", data.Pins[W65C22.PortAPins[bit] - 1].Name);
            Assert.Equal($"PB{bit}", data.Pins[W65C22.PortBPins[bit] - 1].Name);
            Assert.Equal($"D{bit}", data.Pins[W65C22.DataPins[bit] - 1].Name);
        }
        for (var bit = 0; bit < 4; bit++)
            Assert.Equal($"RS{bit}", data.Pins[W65C22.RegisterSelectPins[bit] - 1].Name);
    }

    [Fact]
    public void A_false_pulse_on_PHI2_is_a_falling_edge_the_chip_takes_a_write_on()
    {
        var via = new Via();
        via.Write(W65C22.Ddrb, 0xFF);
        via.Write(W65C22.Orb, 0x00);
        via.Select(W65C22.Orb, write: true);
        via.DriveData(0x5A);

        via.Bench.FalsePulse(via.Part, W65C22.Phi2);

        Assert.Equal(new EdgeThresholds(1.0, 4.0), W65C22.Data.Pins[W65C22.Phi2 - 1].Edge);
        Assert.Equal(0x5A, via.PortValue(via.PortB));
    }

    [Fact]
    public void Writing_DDRB_then_ORB_drives_port_B_and_the_lines_left_as_inputs_float()
    {
        var via = new Via();

        via.Write(W65C22.Ddrb, 0x0F);
        via.Write(W65C22.Orb, 0x55);

        Assert.Equal(
            [NetValue.Strong1, NetValue.Strong0, NetValue.Strong1, NetValue.Strong0, NetValue.Z, NetValue.Z, NetValue.Z, NetValue.Z],
            via.PortB.Select(via.Bench.Read));
        Assert.All(via.PortA, net => Assert.Equal(NetValue.Z, via.Bench.Read(net)));
    }

    [Fact]
    public void All_ones_in_DDRB_put_ORB_on_port_B_and_DDRA_does_the_same_for_port_A()
    {
        var via = new Via();

        via.Write(W65C22.Ddrb, 0xFF);
        via.Write(W65C22.Orb, 0x55);
        via.Write(W65C22.Ddra, 0xFF);
        via.Write(W65C22.Ora, 0xA0);

        Assert.Equal(0x55, via.PortValue(via.PortB));
        Assert.Equal(0xA0, via.PortValue(via.PortA));
        Assert.Equal(0xFF, via.Read(W65C22.Ddrb));
        Assert.Equal(0xFF, via.Read(W65C22.Ddra));
    }

    [Fact]
    public void Reading_IRB_gives_ORB_on_the_outputs_and_the_pins_on_the_inputs()
    {
        var via = new Via();
        via.Write(W65C22.Ddrb, 0x0F);
        via.Write(W65C22.Orb, 0x05);
        for (var bit = 4; bit < 8; bit++)
            via.Bench.Drive(via.PortB[bit], bit is 5 or 7 ? NetValue.Strong1 : NetValue.Strong0);

        Assert.Equal(0xA5, via.Read(W65C22.Orb));
    }

    [Fact]
    public void Reading_IRA_gives_the_pins_and_an_input_at_no_level_reads_X()
    {
        var via = new Via();
        for (var bit = 0; bit < 7; bit++)
            via.Bench.Drive(via.PortA[bit], (0x3C >> bit & 1) != 0 ? NetValue.Strong1 : NetValue.Strong0);

        via.StartRead(W65C22.Ora);

        Assert.Equal(0x3C, via.DataValue(mask: 0x7F));
        Assert.Equal(NetValue.X, via.Bench.Read(via.Data[7]));
    }

    [Fact]
    public void A_read_drives_the_data_bus_only_while_PHI2_is_high()
    {
        var via = new Via();
        via.Write(W65C22.Ddrb, 0xC3);

        via.StartRead(W65C22.Ddrb);
        Assert.Equal(0xC3, via.DataValue());

        via.Bench.Drive(via.Phi2, NetValue.Strong0);
        Assert.Equal(0xC3, via.HeldValue());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public void Unselected_it_lets_go_of_the_data_bus_and_ignores_writes(bool cs1, bool cs2b)
    {
        var via = new Via();
        via.Write(W65C22.Ddrb, 0xFF);
        via.Write(W65C22.Orb, 0x00);

        via.Write(W65C22.Orb, 0xFF, cs1, cs2b);
        via.StartRead(W65C22.Ddrb, cs1, cs2b);

        // It drives nothing strongly: the last byte on the bus is all that stays, held weakly.
        Assert.All(via.Data, net => Assert.True(via.Bench.Read(net) is NetValue.Weak0 or NetValue.Weak1));
        Assert.Equal(0xFF, via.HeldValue());
        Assert.Equal(0x00, via.PortValue(via.PortB));
    }

    [Fact]
    public void A_write_is_taken_on_the_falling_edge_of_PHI2_not_before()
    {
        var via = new Via();
        via.Write(W65C22.Ddrb, 0xFF);
        via.Write(W65C22.Orb, 0x00);

        via.Select(W65C22.Orb, write: true);
        via.DriveData(0x42);
        via.Bench.Drive(via.Phi2, NetValue.Strong1);
        Assert.Equal(0x00, via.PortValue(via.PortB));

        via.Bench.Drive(via.Phi2, NetValue.Strong0);
        Assert.Equal(0x42, via.PortValue(via.PortB));
    }

    [Fact]
    public void RESB_low_clears_DDRB_DDRA_ORB_and_ORA_and_every_port_line_floats()
    {
        var via = new Via();
        via.Write(W65C22.Ddrb, 0xFF);
        via.Write(W65C22.Orb, 0x55);
        via.Write(W65C22.Ddra, 0xFF);
        via.Write(W65C22.Ora, 0xAA);

        via.Bench.Drive(via.Resb, NetValue.Strong0);
        Assert.All([.. via.PortA, .. via.PortB], net => Assert.Equal(NetValue.Z, via.Bench.Read(net)));
        via.Bench.Drive(via.Resb, NetValue.Strong1);

        Assert.Equal(0x00, via.Read(W65C22.Ddrb));
        Assert.Equal(0x00, via.Read(W65C22.Ddra));
        via.Write(W65C22.Ddrb, 0xFF);
        via.Write(W65C22.Ddra, 0xFF);
        Assert.Equal(0x00, via.PortValue(via.PortB));
        Assert.Equal(0x00, via.PortValue(via.PortA));
    }

    [Fact]
    public void Registers_4_to_15_wait_for_their_milestones_they_read_00_and_writing_them_does_nothing()
    {
        var via = new Via();
        via.Write(W65C22.Ddrb, 0xFF);
        via.Write(W65C22.Orb, 0x55);
        via.Write(W65C22.Ddra, 0x0F);
        via.Write(W65C22.Ora, 0x0A);

        for (var register = 4; register < 16; register++)
        {
            via.Write(register, 0xFF);
            Assert.Equal(0x00, via.Read(register));
        }

        Assert.Equal(0x55, via.Read(W65C22.Orb));
        Assert.Equal(0xFF, via.Read(W65C22.Ddrb));
        Assert.Equal(0x0F, via.Read(W65C22.Ddra));
        Assert.Equal(0x55, via.PortValue(via.PortB));
        Assert.Equal(0x0A, via.PortValue(via.PortA, mask: 0x0F));
        Assert.All(via.PortA.Skip(4), net => Assert.Equal(NetValue.Z, via.Bench.Read(net)));
        Assert.Equal(NetValue.Z, via.Bench.Read(via.Irqb));
    }

    [Fact]
    public void Without_power_its_pins_are_released_and_at_power_on_its_ports_come_from_the_seed_until_a_reset()
    {
        var first = PortsAtPowerOn(seed: 3);

        Assert.Equal(first, PortsAtPowerOn(seed: 3));
        Assert.NotEqual(first, PortsAtPowerOn(seed: 4));
    }

    [Fact]
    public void Its_silkscreen_reads_the_W65C22S_untranslated()
    {
        Assert.Same(W65C22.Data.Drawing, new W65C22Part().Drawing);
        Assert.Equal("W65C22S6TPG-14", W65C22Drawing.Marking);
    }

    /// <summary>Port A and port B as they are driven right after power-on, RESB high.</summary>
    private static NetValue[] PortsAtPowerOn(ulong seed)
    {
        var via = new Via(seed, modelsSupplies: true);
        via.Bench.Drive(via.Resb, NetValue.Strong1);
        Assert.False(via.Bench.IsPowered(via.Part));
        Assert.All([.. via.PortA, .. via.PortB], net => Assert.Equal(NetValue.Z, via.Bench.Read(net)));

        via.Bench.Drive(via.Vdd, NetValue.Strong1);
        via.Bench.Drive(via.Vss, NetValue.Strong0);
        Assert.True(via.Bench.IsPowered(via.Part));
        return [.. via.PortA.Concat(via.PortB).Select(via.Bench.Read)];
    }

    [Fact]
    public void Its_port_and_control_outputs_have_50_ohms_inside_and_the_others_none()
    {
        var withOhms = W65C22.Data.Pins.Where(pin => pin.OutputOhms > 0).Select(pin => pin.Name).ToList();

        Assert.Equal(
            ((string[])[.. Enumerable.Range(0, 8).Select(bit => $"PA{bit}"), .. Enumerable.Range(0, 8).Select(bit => $"PB{bit}"), "CA2", "CB1", "CB2"]).Order(),
            withOhms.Order());
        Assert.All(W65C22.Data.Pins.Where(pin => pin.OutputOhms > 0), pin => Assert.Equal(50, pin.OutputOhms));
    }

    [Fact]
    public void An_output_at_1_through_220_ohms_and_an_LED_to_ground_pushes_about_11_mA()
    {
        var via = new Via();
        via.Write(2, 0x01); // DDRB: PB0 an output
        via.Write(0, 0x01); // ORB: PB0 at 1
        var (anode, cathode) = (via.Bench.AddNet(), via.Bench.AddNet());
        var led = via.Bench.Place(Led.Data, new LedChip());
        var resistor = via.Bench.Place(Resistor220.Data, chip: null);
        via.Bench.Connect(resistor, 1, via.PortB[0]);
        via.Bench.Connect(resistor, 2, anode);
        via.Bench.Connect(led, Led.Anode, anode);
        via.Bench.Connect(led, Led.Cathode, cathode);
        via.Bench.Drive(cathode, NetValue.Strong0);

        Assert.InRange(via.Bench.Current(led, 0), 0.0105, 0.0115);
        Assert.Equal(1, via.Bench.Visual(led, "brightness"));
    }

    [Fact]
    public void An_LED_straight_on_an_output_burns_out_after_one_second_and_a_half_and_the_output_goes_on()
    {
        var via = new Via();
        via.Write(2, 0x01); // DDRB: PB0 an output
        via.Write(0, 0x01); // ORB: PB0 at 1
        var cathode = via.Bench.AddNet();
        via.Bench.Drive(cathode, NetValue.Strong0);
        var led = via.Bench.Place(Led.Data, new LedChip());
        via.Bench.Connect(led, Led.Anode, via.PortB[0]);
        via.Bench.Connect(led, Led.Cathode, cathode);
        Assert.Equal(0.050, via.Bench.Current(led, Led.Element), 1e-6);

        via.Bench.Advance(1_485_000_000);
        Assert.False(via.Bench.IsBurnt(led, Led.Element));
        Assert.InRange(via.Bench.Overload(led, Led.Element), 0.98, 1);
        via.Bench.Advance(30_000_000);

        Assert.True(via.Bench.IsBurnt(led, Led.Element));
        Assert.Equal((0, 0), (via.Bench.Overload(led, Led.Element), via.Bench.Visual(led, "brightness")));
        Assert.Equal((NetValue.Strong1, 5.0), (via.Bench.Read(via.PortB[0]), Math.Round(via.Bench.Voltage(via.PortB[0]), 6)));
    }

    /// <summary>A 65C22 on the bench, every pin on a net of its own, reset once so that it starts cleared.</summary>
    [Fact]
    public void The_last_byte_the_bus_carried_is_held_weakly_once_released_whether_selected_or_not()
    {
        var via = new Via();

        via.Write(W65C22.Orb, 0x5A, cs1: false);
        Assert.Equal(0x5A, via.HeldValue());

        via.Write(W65C22.Orb, 0xC4);
        Assert.Equal(0xC4, via.HeldValue());

        via.Write(W65C22.Orb, 0x1E, cs2b: true);
        Assert.Equal(0x1E, via.HeldValue());
    }

    [Fact]
    public void The_byte_is_held_without_a_clock_and_for_as_long_as_the_chip_is_powered()
    {
        var via = new Via();
        via.Write(W65C22.Ddrb, 0xFF);
        via.Write(W65C22.Orb, 0x99, cs1: false);

        via.Bench.Advance(10_000_000_000);

        Assert.Equal(0x99, via.HeldValue());
        Assert.Equal(NetValue.Strong0, via.Bench.Read(via.Phi2));
    }

    [Fact]
    public void A_strong_output_wins_over_the_held_level_and_becomes_the_held_one_once_released()
    {
        var via = new Via();
        via.Write(W65C22.Orb, 0xFF, cs1: false);
        Assert.Equal(0xFF, via.HeldValue());

        via.Bench.Drive(via.Data[0], NetValue.Strong0);
        via.Bench.Drive(via.Data[7], NetValue.Strong0);
        Assert.Equal(NetValue.Strong0, via.Bench.Read(via.Data[0]));
        Assert.Equal(NetValue.Strong0, via.Bench.Read(via.Data[7]));
        Assert.Equal(NetValue.Weak1, via.Bench.Read(via.Data[3]));

        via.EndCycle();
        via.Bench.Drive(via.Data[0], NetValue.Z);
        via.Bench.Drive(via.Data[7], NetValue.Z);
        Assert.Equal(0x7E, via.HeldValue());
    }

    [Fact]
    public void A_level_another_chip_drives_for_a_moment_inside_a_cycle_is_not_the_one_held()
    {
        var via = new Via();
        via.Write(W65C22.Orb, 0x3C, cs1: false);

        // A memory answering for an instant an address the decoder is about to deselect.
        via.DriveData(0xC3);
        via.ReleaseData();

        Assert.Equal(0x3C, via.HeldValue());
    }

    [Fact]
    public void Its_own_data_register_read_becomes_the_held_byte_when_PHI2_falls()
    {
        var via = new Via();
        via.Write(W65C22.Ddra, 0x3C);

        Assert.Equal(0x3C, via.Read(W65C22.Ddra));

        Assert.Equal(0x3C, via.HeldValue());
    }

    [Fact]
    public void Cutting_the_supply_leaves_nothing_held_and_switching_it_back_on_draws_a_new_byte_from_the_seed()
    {
        var via = new Via(seed: 3, modelsSupplies: true);
        via.PowerOn();
        via.HeldValue();
        via.Bench.Drive(via.Vdd, NetValue.Z);

        Assert.All(via.Data, net => Assert.Equal(NetValue.Z, via.Bench.Read(net)));

        via.PowerOn();
        via.HeldValue();
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(3UL)]
    [InlineData(4UL)]
    [InlineData(5UL)]
    public void At_power_on_a_line_nothing_drives_takes_a_level_from_the_seed_and_keeps_it(ulong seed)
    {
        var first = new Via(seed);
        var second = new Via(seed);

        var held = first.HeldValue();
        first.Bench.Advance(1_000_000);

        Assert.Equal(held, first.HeldValue());
        Assert.Equal(held, second.HeldValue());
    }

    [Fact]
    public void Different_seeds_do_not_all_give_the_same_byte()
    {
        var bytes = new ulong[] { 1, 2, 3, 4, 5, 6, 7, 8 }.Select(seed => new Via(seed).HeldValue()).Distinct();

        Assert.True(bytes.Count() > 1);
    }

    [Theory]
    [InlineData(true, NetValue.Weak1)]
    [InlineData(false, NetValue.Weak0)]
    public void A_resistor_to_a_rail_sets_the_line_the_chip_lets_go_then_holds_what_settles_without_oscillating(bool toPlus, NetValue expected)
    {
        var via = new Via();
        via.Write(W65C22.Orb, toPlus ? 0x00 : 0xFF, cs1: false);
        var bench = via.Bench;
        var resistor = bench.Place(ResistorOf(4700), chip: null);
        var rail = bench.AddNet();
        bench.Connect(resistor, 1, rail);
        bench.Connect(resistor, 2, via.Data[2]);

        bench.Drive(rail, toPlus ? NetValue.Strong1 : NetValue.Strong0);
        var settled = bench.Read(via.Data[2]);
        bench.Advance(1_000_000);

        Assert.Equal(expected, settled);
        Assert.Equal(expected, bench.Read(via.Data[2]));
        // The other lines keep the byte.
        Assert.Equal(toPlus ? 0x00 : 0xFB, via.HeldValue(skip: 2));
    }

    [Fact]
    public void RESB_CS2B_CS1_and_PHI2_left_in_the_air_are_driven_by_nothing_so_they_still_read_noise()
    {
        var bench = new PartTestBench(seed: 9);
        var part = bench.Place(W65C22.Data, new W65C22());
        var nets = new[] { W65C22.Resb, W65C22.Cs2b, W65C22.Cs1, W65C22.Phi2 }
            .Select(pin => { var net = bench.AddNet(); bench.Connect(part, pin, net); return net; })
            .ToArray();

        Assert.All(nets, net => Assert.Equal(NetValue.Z, bench.Read(net)));
    }

    // ---- The work the chip leaves out, idle, changes nothing (ticket #431). ----

    [Fact]
    public void Unselected_and_with_no_clock_edge_it_drives_none_of_its_pins()
    {
        var via = new Via(counted: true);
        via.Write(W65C22.Ddrb, 0xFF);
        via.Write(W65C22.Orb, 0x55);
        via.Write(W65C22.Orb, 0x00, cs1: false);
        var drives = via.Drives;

        via.DriveData(0x3C);
        via.Bench.Drive(via.Rs[0], NetValue.Strong1);
        via.Bench.Drive(via.PortA[0], NetValue.Strong1);

        Assert.Equal(drives, via.Drives);
        via.EndCycle();
        via.ReleaseData();
        Assert.Equal(0x3C, via.HeldValue());
        Assert.Equal(0x55, via.PortValue(via.PortB));
    }

    [Fact]
    public void Selected_and_deselected_while_PHI2_is_high_the_data_bus_follows_and_keeps_the_byte_read()
    {
        var via = new Via();
        via.Write(W65C22.Ddrb, 0xC3);
        via.Write(W65C22.Ddra, 0x5A, cs1: false);
        via.StartRead(W65C22.Ddrb, cs1: false);
        Assert.Equal(0x5A, via.HeldValue());

        for (var time = 0; time < 2; time++)
        {
            via.Bench.Drive(via.Cs1, NetValue.Strong1);
            Assert.Equal(0xC3, via.DataValue());
            via.Bench.Drive(via.Cs2b, NetValue.Strong1);
            Assert.Equal(0xC3, via.HeldValue());
            via.Bench.Drive(via.Cs2b, NetValue.Strong0);
            Assert.Equal(0xC3, via.DataValue());
            via.Bench.Drive(via.Cs1, NetValue.Strong0);
            Assert.Equal(0xC3, via.HeldValue());
        }
    }

    [Theory]
    [InlineData(NetValue.X)]
    [InlineData(NetValue.Z)]
    public void A_select_line_at_no_level_selects_nothing_and_takes_no_write(NetValue level)
    {
        foreach (var select in new Func<Via, BenchNet>[] { via => via.Cs1, via => via.Cs2b })
        {
            var via = new Via();
            via.Write(W65C22.Ddrb, 0xFF);
            via.Write(W65C22.Orb, 0x11);

            via.Select(W65C22.Orb, write: true);
            via.Bench.Drive(select(via), level);
            via.DriveData(0x99);
            via.EndCycle();
            Assert.Equal(0x11, via.PortValue(via.PortB));

            via.ReleaseData();
            via.Bench.Drive(via.Rwb, NetValue.Strong1);
            via.Bench.Drive(via.Phi2, NetValue.Strong1);
            Assert.Equal(0x99, via.HeldValue());
            via.Bench.Drive(select(via), select(via) == via.Cs1 ? NetValue.Strong1 : NetValue.Strong0);
            Assert.Equal(0x11, via.DataValue());
        }
    }

    [Fact]
    public void RESB_low_in_the_middle_of_a_read_releases_the_ports_and_the_bus_and_the_next_writes_drive_again()
    {
        var via = new Via();
        via.Write(W65C22.Ddrb, 0xFF);
        via.Write(W65C22.Orb, 0x55);
        via.StartRead(W65C22.Ddrb);

        via.Bench.Drive(via.Resb, NetValue.Strong0);
        Assert.All(via.PortB, net => Assert.Equal(NetValue.Z, via.Bench.Read(net)));
        Assert.Equal(0xFF, via.HeldValue());
        via.Bench.Drive(via.Resb, NetValue.Strong1);
        Assert.All(via.PortB, net => Assert.Equal(NetValue.Z, via.Bench.Read(net)));
        Assert.Equal(0x00, via.DataValue());

        via.Bench.Drive(via.Phi2, NetValue.Strong0);
        via.Write(W65C22.Ddrb, 0xFF);
        via.Write(W65C22.Orb, 0x55);
        Assert.Equal(0x55, via.PortValue(via.PortB));
    }

    [Fact]
    public void A_direction_changed_drives_or_releases_the_lines_at_once()
    {
        var via = new Via();
        via.Write(W65C22.Orb, 0xA5);
        via.Write(W65C22.Ora, 0x3C);

        foreach (var direction in new[] { 0xFF, 0x0F, 0x00, 0xF0, 0xFF })
        {
            via.Write(W65C22.Ddrb, direction);
            via.Write(W65C22.Ddra, direction);
            for (var bit = 0; bit < 8; bit++)
            {
                NetValue Level(int output) => (direction >> bit & 1) == 0 ? NetValue.Z
                    : (output >> bit & 1) != 0 ? NetValue.Strong1 : NetValue.Strong0;
                Assert.Equal(Level(0xA5), via.Bench.Read(via.PortB[bit]));
                Assert.Equal(Level(0x3C), via.Bench.Read(via.PortA[bit]));
            }
        }
    }

    [Theory]
    [InlineData(W65C22.Ora)]
    [InlineData(W65C22.Orb)]
    public void An_input_pin_that_moves_while_it_is_read_moves_the_data_line(int register)
    {
        var via = new Via();
        var port = register == W65C22.Ora ? via.PortA : via.PortB;
        foreach (var net in port)
            via.Bench.Drive(net, NetValue.Strong0);
        via.StartRead(register);
        Assert.Equal(0x00, via.DataValue());

        via.Bench.Drive(port[2], NetValue.Strong1);
        Assert.Equal(0x04, via.DataValue());
        via.Bench.Drive(port[2], NetValue.X);
        Assert.Equal(NetValue.X, via.Bench.Read(via.Data[2]));
        via.Bench.Drive(port[2], NetValue.Strong0);
        Assert.Equal(0x00, via.DataValue());
    }

    [Fact]
    public void At_each_power_on_the_ports_and_the_bus_are_driven_again_even_at_the_levels_of_before()
    {
        // A twin with the same seed says what the second power-on draws: the ports, then the byte on the bus.
        var (ports, held) = DrawnAtSecondPowerOn();
        var via = new Via(seed: 3, modelsSupplies: true);
        via.Bench.Drive(via.Resb, NetValue.Strong1);
        via.PowerOn();
        via.Write(W65C22.Orb, ports.Orb);
        via.Write(W65C22.Ora, ports.Ora);
        via.Write(W65C22.Ddrb, ports.Ddrb);
        via.Write(W65C22.Ddra, ports.Ddra);
        via.Write(W65C22.Orb, held, cs1: false);
        Assert.Equal(held, via.HeldValue());
        var before = via.PortA.Concat(via.PortB).Select(via.Bench.Read).ToArray();

        via.Bench.Drive(via.Vdd, NetValue.Strong0);
        Assert.All([.. via.PortA, .. via.PortB, .. via.Data], net => Assert.Equal(NetValue.Z, via.Bench.Read(net)));
        via.Bench.Drive(via.Vdd, NetValue.Strong1);

        Assert.Equal(before, via.PortA.Concat(via.PortB).Select(via.Bench.Read).ToArray());
        Assert.Equal(held, via.HeldValue());
    }

    private static ((int Orb, int Ora, int Ddrb, int Ddra) Ports, int Held) DrawnAtSecondPowerOn()
    {
        var twin = new Via(seed: 3, modelsSupplies: true);
        twin.Bench.Drive(twin.Resb, NetValue.Strong1);
        twin.PowerOn();
        twin.Bench.Drive(twin.Vdd, NetValue.Strong0);
        twin.Bench.Drive(twin.Vdd, NetValue.Strong1);
        var held = twin.HeldValue();
        twin.Bench.Drive(twin.Phi2, NetValue.Strong0);
        var (ddrb, ddra) = (twin.Read(W65C22.Ddrb), twin.Read(W65C22.Ddra));
        twin.ReleaseData();
        twin.Write(W65C22.Ddrb, 0xFF);
        twin.Write(W65C22.Ddra, 0xFF);
        return ((twin.PortValue(twin.PortB), twin.PortValue(twin.PortA), ddrb, ddra), held);
    }

    [Fact]
    public void A_false_pulse_on_PHI2_changes_no_port_of_an_unselected_chip_and_takes_the_byte_on_the_bus()
    {
        var via = new Via();
        via.Write(W65C22.Ddrb, 0xFF);
        via.Write(W65C22.Orb, 0x42);
        via.Select(W65C22.Orb, write: true, cs1: false);
        via.DriveData(0x99);

        via.Bench.FalsePulse(via.Part, W65C22.Phi2);
        via.ReleaseData();

        Assert.Equal(0x42, via.PortValue(via.PortB));
        Assert.Equal(0x99, via.HeldValue());
    }

    private static PartData ResistorOf(double ohms) =>
        new("test.resistor", "test.part.resistor", Resistor.Data.Pins, Resistor.Data.Package, new Money(1), resistors: [new ResistorData(1, 2, ohms)]);

    private sealed class Via
    {
        private readonly DriveCounter? _counter;

        public Via(ulong seed = 1, bool modelsSupplies = false, bool counted = false)
        {
            Bench = new PartTestBench(seed, modelsSupplies);
            _counter = counted ? new DriveCounter(new W65C22()) : null;
            Part = Bench.Place(W65C22.Data, (IChip?)_counter ?? new W65C22());
            PortA = [.. Enumerable.Range(0, 8).Select(bit => Wire(W65C22.PortAPins[bit]))];
            PortB = [.. Enumerable.Range(0, 8).Select(bit => Wire(W65C22.PortBPins[bit]))];
            Data = [.. Enumerable.Range(0, 8).Select(bit => Wire(W65C22.DataPins[bit]))];
            Rs = [.. Enumerable.Range(0, 4).Select(bit => Wire(W65C22.RegisterSelectPins[bit]))];
            Rwb = Wire(W65C22.Rwb);
            Cs1 = Wire(W65C22.Cs1);
            Cs2b = Wire(W65C22.Cs2b);
            Phi2 = Wire(W65C22.Phi2);
            Resb = Wire(W65C22.Resb);
            Irqb = Wire(W65C22.Irqb);
            Vdd = Wire(W65C22.Vdd);
            Vss = Wire(W65C22.Vss);
            if (modelsSupplies) return;

            Bench.Drive(Phi2, NetValue.Strong0);
            Bench.Drive(Rwb, NetValue.Strong1);
            Bench.Drive(Resb, NetValue.Strong0);
            Bench.Drive(Resb, NetValue.Strong1);
        }

        /// <summary>Gives the supply pins their levels, as the power module does.</summary>
        public void PowerOn()
        {
            Bench.Drive(Vdd, NetValue.Strong1);
            Bench.Drive(Vss, NetValue.Strong0);
        }

        /// <summary>How many times a counted chip has driven a pin.</summary>
        public int Drives => _counter!.Drives;

        public PartTestBench Bench { get; }
        public BenchPart Part { get; }
        public BenchNet[] PortA { get; }
        public BenchNet[] PortB { get; }
        public BenchNet[] Data { get; }
        public BenchNet[] Rs { get; }
        public BenchNet Rwb { get; }
        public BenchNet Cs1 { get; }
        public BenchNet Cs2b { get; }
        public BenchNet Phi2 { get; }
        public BenchNet Resb { get; }
        public BenchNet Irqb { get; }
        public BenchNet Vdd { get; }
        public BenchNet Vss { get; }

        /// <summary>Selects the register, PHI2 low, the chip selected unless said otherwise.</summary>
        public void Select(int register, bool write, bool cs1 = true, bool cs2b = false)
        {
            Bench.Drive(Phi2, NetValue.Strong0);
            Bench.Drive(Cs1, Strong(cs1));
            Bench.Drive(Cs2b, Strong(cs2b));
            for (var bit = 0; bit < 4; bit++)
                Bench.Drive(Rs[bit], Strong((register >> bit & 1) != 0));
            Bench.Drive(Rwb, Strong(!write));
        }

        public void DriveData(int value)
        {
            for (var bit = 0; bit < 8; bit++)
                Bench.Drive(Data[bit], Strong((value >> bit & 1) != 0));
        }

        /// <summary>A whole write cycle, as the processor does it: PHI2 rises, then falls with the data on the bus.</summary>
        public void Write(int register, int value, bool cs1 = true, bool cs2b = false)
        {
            Select(register, write: true, cs1, cs2b);
            DriveData(value);
            Bench.Drive(Phi2, NetValue.Strong1);
            Bench.Drive(Phi2, NetValue.Strong0);
            ReleaseData();
            Bench.Drive(Rwb, NetValue.Strong1);
        }

        /// <summary>A read cycle up to PHI2 high, the register on the data bus.</summary>
        public void StartRead(int register, bool cs1 = true, bool cs2b = false)
        {
            Select(register, write: false, cs1, cs2b);
            Bench.Drive(Phi2, NetValue.Strong1);
        }

        /// <summary>A whole read cycle: the byte on the data bus while PHI2 is high.</summary>
        public int Read(int register)
        {
            StartRead(register);
            var value = DataValue();
            Bench.Drive(Phi2, NetValue.Strong0);
            return value;
        }

        /// <summary>The byte on D0–D7; each line under the mask must be strong.</summary>
        public int DataValue(int mask = 0xFF) => Value(Data, mask);

        /// <summary>The byte on a port's lines; each line under the mask must be strong.</summary>
        public int PortValue(BenchNet[] port, int mask = 0xFF) => Value(port, mask);

        private int Value(BenchNet[] nets, int mask)
        {
            var value = 0;
            for (var bit = 0; bit < 8; bit++)
            {
                if ((mask >> bit & 1) == 0) continue;
                var level = Bench.Read(nets[bit]);
                Assert.True(level is NetValue.Strong0 or NetValue.Strong1, $"line {bit} is {level}");
                if (level == NetValue.Strong1) value |= 1 << bit;
            }
            return value;
        }

        /// <summary>The byte held on D0–D7; each line must be weak.</summary>
        public int HeldValue(int skip = -1)
        {
            var value = 0;
            for (var bit = 0; bit < 8; bit++)
            {
                if (bit == skip) continue;
                var level = Bench.Read(Data[bit]);
                Assert.True(level is NetValue.Weak0 or NetValue.Weak1, $"line {bit} is {level}");
                if (level == NetValue.Weak1) value |= 1 << bit;
            }
            return value;
        }

        /// <summary>The end of a cycle: PHI2 rises, then falls, whatever stands on the bus being the cycle's byte.</summary>
        public void EndCycle()
        {
            Bench.Drive(Phi2, NetValue.Strong1);
            Bench.Drive(Phi2, NetValue.Strong0);
        }

        public void ReleaseData()
        {
            foreach (var net in Data)
                Bench.Drive(net, NetValue.Z);
        }

        private BenchNet Wire(int pin)
        {
            var net = Bench.AddNet();
            Bench.Connect(Part, pin, net);
            return net;
        }

        private static NetValue Strong(bool high) => high ? NetValue.Strong1 : NetValue.Strong0;
    }

    /// <summary>The chip, its context wrapped to count the pins it drives.</summary>
    private sealed class DriveCounter(IChip chip) : IChip, IChipContext
    {
        private IChipContext _context = null!;

        public int Drives { get; private set; }

        public void OnPowerOn(IChipContext context) => chip.OnPowerOn(Wrap(context));
        public void OnInputsChanged(IChipContext context) => chip.OnInputsChanged(Wrap(context));
        public void OnScheduledEvent(IChipContext context, int eventId) => chip.OnScheduledEvent(Wrap(context), eventId);
        public void OnFalsePulse(IChipContext context, int pin) => chip.OnFalsePulse(Wrap(context), pin);

        private DriveCounter Wrap(IChipContext context)
        {
            _context = context;
            return this;
        }

        long IChipContext.Now => _context.Now;
        SeededRandom IChipContext.Random => _context.Random;
        NetValue IChipContext.Read(int pin) => _context.Read(pin);
        void IChipContext.Schedule(long delayNanoseconds, int eventId) => _context.Schedule(delayNanoseconds, eventId);

        void IChipContext.Drive(int pin, NetValue value)
        {
            Drives++;
            _context.Drive(pin, value);
        }
    }
}
