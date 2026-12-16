namespace RetroComputer.Modding.Testing.Tests;

public sealed class PartTestBenchTests
{
    [Fact]
    public void An_inverter_inverts_at_once()
    {
        var bench = new PartTestBench(seed: 1);
        var a = bench.AddNet();
        var y = bench.AddNet();
        var inverter = bench.Place(TestParts.InverterData, new Inverter());
        bench.Connect(inverter, "A", a);
        bench.Connect(inverter, "Y", y);

        bench.Drive(a, NetValue.Strong1);
        Assert.Equal(NetValue.Strong0, bench.Read(y));

        bench.Drive(a, NetValue.Weak0);
        Assert.Equal(NetValue.Strong1, bench.Read(y));

        Assert.Equal(0, bench.Now);
    }

    [Fact]
    public void Inverters_in_a_chain_settle_together()
    {
        var bench = new PartTestBench(seed: 1);
        var a = bench.AddNet();
        var b = bench.AddNet();
        var c = bench.AddNet();
        var first = bench.Place(TestParts.InverterData, new Inverter());
        var second = bench.Place(TestParts.InverterData, new Inverter());
        bench.Connect(first, 1, a);
        bench.Connect(first, 2, b);
        bench.Connect(second, 1, b);
        bench.Connect(second, 2, c);

        bench.Drive(a, NetValue.Strong0);

        Assert.Equal(NetValue.Strong1, bench.Read(b));
        Assert.Equal(NetValue.Strong0, bench.Read(c));
    }

    [Fact]
    public void A_placed_part_is_settled_once_even_with_nothing_wired()
    {
        var bench = new PartTestBench(seed: 1);
        var inverter = new Inverter();

        bench.Place(TestParts.InverterData, inverter);
        var y = bench.AddNet();
        bench.Connect(bench.Place(TestParts.InverterData, new Inverter()), "Y", y);

        Assert.Equal(1, inverter.InputsChangedCalls);
        Assert.Equal(NetValue.X, bench.Read(y));
    }

    [Fact]
    public void A_placed_part_is_powered_on_once_before_it_is_settled()
    {
        var bench = new PartTestBench(seed: 1);
        var calls = new List<string>();
        var net = bench.AddNet();

        var part = bench.Place(TestParts.TieData, new PowerOnRecorder(calls));
        bench.Connect(part, "OUT", net);

        Assert.Equal(["power-on", "inputs-changed", "inputs-changed"], calls);
    }

    [Fact]
    public void A_flip_flop_drives_what_it_latched_after_its_delay()
    {
        var bench = new PartTestBench(seed: 1);
        var d = bench.AddNet();
        var clk = bench.AddNet();
        var q = bench.AddNet();
        var flipFlop = bench.Place(TestParts.FlipFlopData, new FlipFlop());
        bench.Connect(flipFlop, "D", d);
        bench.Connect(flipFlop, "CLK", clk);
        bench.Connect(flipFlop, "Q", q);
        bench.Drive(clk, NetValue.Strong0);
        bench.Drive(d, NetValue.Strong1);

        bench.Drive(clk, NetValue.Strong1);
        bench.Drive(d, NetValue.Strong0);
        Assert.Equal(NetValue.Z, bench.Read(q));

        bench.Advance(FlipFlop.DelayNs - 1);
        Assert.Equal(NetValue.Z, bench.Read(q));

        bench.Advance(1);
        Assert.Equal(NetValue.Strong1, bench.Read(q));
        Assert.Equal(FlipFlop.DelayNs, bench.Now);
    }

    [Fact]
    public void A_net_no_one_drives_is_Z()
    {
        var bench = new PartTestBench(seed: 1);

        Assert.Equal(NetValue.Z, bench.Read(bench.AddNet()));
    }

    [Fact]
    public void Releasing_a_net_leaves_it_to_its_other_drivers()
    {
        var bench = new PartTestBench(seed: 1);
        var net = bench.AddNet();
        bench.Connect(bench.Place(TestParts.TieData, new Tie(NetValue.Weak1)), "OUT", net);

        bench.Drive(net, NetValue.Strong0);
        Assert.Equal(NetValue.Strong0, bench.Read(net));

        bench.Drive(net, NetValue.Z);
        Assert.Equal(NetValue.Weak1, bench.Read(net));
    }

    [Theory]
    [InlineData(NetValue.Strong1, NetValue.Strong0, NetValue.X)]
    [InlineData(NetValue.Strong1, NetValue.Weak0, NetValue.Strong1)]
    [InlineData(NetValue.Weak1, NetValue.Strong0, NetValue.Strong0)]
    [InlineData(NetValue.Weak1, NetValue.Weak1, NetValue.Weak1)]
    public void Drivers_of_a_net_combine(NetValue partDrive, NetValue benchDrive, NetValue expected)
    {
        var bench = new PartTestBench(seed: 1);
        var net = bench.AddNet();
        bench.Connect(bench.Place(TestParts.TieData, new Tie(partDrive)), "OUT", net);

        bench.Drive(net, benchDrive);

        Assert.Equal(expected, bench.Read(net));
    }

    [Fact]
    public void Two_parts_that_disagree_give_X()
    {
        var bench = new PartTestBench(seed: 1);
        var net = bench.AddNet();
        bench.Connect(bench.Place(TestParts.TieData, new Tie(NetValue.Strong0)), "OUT", net);
        bench.Connect(bench.Place(TestParts.TieData, new Tie(NetValue.Strong1)), "OUT", net);

        Assert.Equal(NetValue.X, bench.Read(net));
    }

    [Fact]
    public void An_unwired_pin_reads_Z()
    {
        var bench = new PartTestBench(seed: 1);
        var reader = new PinReader();

        bench.Place(TestParts.TriggerData, reader);

        Assert.Equal(NetValue.Z, reader.LastRead);
    }

    [Fact]
    public void A_drive_on_an_unwired_pin_goes_nowhere()
    {
        var bench = new PartTestBench(seed: 1);
        var net = bench.AddNet();
        bench.Place(TestParts.TieData, new Tie(NetValue.Strong1));

        Assert.Equal(NetValue.Z, bench.Read(net));
    }

    [Fact]
    public void Wiring_a_driven_pin_drives_the_net()
    {
        var bench = new PartTestBench(seed: 1);
        var net = bench.AddNet();
        var tie = bench.Place(TestParts.TieData, new Tie(NetValue.Strong1));

        bench.Connect(tie, "OUT", net);

        Assert.Equal(NetValue.Strong1, bench.Read(net));
    }

    [Fact]
    public void Events_arrive_in_simulated_time_order_and_in_scheduling_order_at_equal_time()
    {
        var bench = new PartTestBench(seed: 1);
        var go = bench.AddNet();
        var log = new List<(long, int)>();
        var part = bench.Place(TestParts.TriggerData, new Trigger([(30, 1), (10, 2), (20, 3), (10, 4), (0, 5), (10, 6)], log));
        bench.Connect(part, "GO", go);

        bench.Drive(go, NetValue.Strong1);
        bench.Advance(100);

        Assert.Equal([(0L, 5), (10L, 2), (10L, 4), (10L, 6), (20L, 3), (30L, 1)], log);
        Assert.Equal(100, bench.Now);
    }

    [Fact]
    public void At_equal_time_events_of_different_parts_arrive_in_scheduling_order()
    {
        var bench = new PartTestBench(seed: 1);
        var go = bench.AddNet();
        var log = new List<(long, int)>();
        var second = bench.Place(TestParts.TriggerData, new Trigger([(5, 2)], log));
        var first = bench.Place(TestParts.TriggerData, new Trigger([(5, 1)], log));
        bench.Connect(first, "GO", go);
        bench.Drive(go, NetValue.Strong1);
        bench.Connect(second, "GO", go);

        bench.Advance(5);

        Assert.Equal([(5L, 1), (5L, 2)], log);
    }

    [Fact]
    public void An_event_beyond_the_advance_waits()
    {
        var bench = new PartTestBench(seed: 1);
        var go = bench.AddNet();
        var log = new List<(long, int)>();
        bench.Connect(bench.Place(TestParts.TriggerData, new Trigger([(50, 1)], log)), "GO", go);
        bench.Drive(go, NetValue.Strong1);

        bench.Advance(49);
        Assert.Empty(log);

        bench.Advance(1);
        Assert.Equal([(50L, 1)], log);
    }

    [Fact]
    public void The_same_seed_gives_the_same_draws_and_another_seed_other_draws()
    {
        Assert.Equal(Roll(seed: 9), Roll(seed: 9));
        Assert.NotEqual(Roll(seed: 9), Roll(seed: 10));
    }

    [Fact]
    public void The_bench_draws_from_the_contract_source()
    {
        var expected = new SeededRandom(9);

        Assert.Equal(expected.NextUInt64(), Roll(seed: 9)[0]);
    }

    [Fact]
    public void A_net_that_does_not_settle_goes_X()
    {
        var bench = new PartTestBench(seed: 1);
        var loop = bench.AddNet();
        var inverter = new Inverter();
        var placed = bench.Place(TestParts.InverterData, inverter);
        bench.Drive(loop, NetValue.Weak1);
        bench.Connect(placed, "A", loop);

        bench.Connect(placed, "Y", loop);

        Assert.Equal(NetValue.X, bench.Read(loop));
        Assert.InRange(inverter.InputsChangedCalls, PartTestBench.MaxSettlingRounds, PartTestBench.MaxSettlingRounds + 5);
    }

    [Fact]
    public void Events_beyond_the_queue_s_first_capacity_are_all_delivered()
    {
        var bench = new PartTestBench(seed: 1);
        var go = bench.AddNet();
        var log = new List<(long, int)>();
        var plan = Enumerable.Range(0, 1000).Select(i => ((long)(1000 - i), i)).ToArray();
        bench.Connect(bench.Place(TestParts.TriggerData, new Trigger(plan, log)), "GO", go);
        bench.Drive(go, NetValue.Strong1);

        bench.Advance(1000);

        Assert.Equal(Enumerable.Range(0, 1000).Reverse(), log.Select(entry => entry.Item2));
    }

    [Fact]
    public void A_part_reads_and_drives_only_its_own_pins()
    {
        var bench = new PartTestBench(seed: 1);

        Assert.Throws<ArgumentOutOfRangeException>(() => bench.Place(TestParts.TieData, new PinToucher(read: 2)));
        Assert.Throws<ArgumentOutOfRangeException>(() => bench.Place(TestParts.TieData, new PinToucher(drive: 0)));
    }

    [Fact]
    public void An_event_cannot_be_scheduled_in_the_past()
    {
        var bench = new PartTestBench(seed: 1);
        var go = bench.AddNet();
        bench.Connect(bench.Place(TestParts.TriggerData, new Trigger([(-1, 1)], [])), "GO", go);

        Assert.Throws<ArgumentOutOfRangeException>(() => bench.Drive(go, NetValue.Strong1));
    }

    [Fact]
    public void Wiring_by_an_unknown_or_ambiguous_pin_name_is_refused()
    {
        var bench = new PartTestBench(seed: 1);
        var twoGrounds = new PartData(
            "test.grounds", "test.part.grounds",
            [new(1, "GND", PinKind.Power), new(2, "GND", PinKind.Power)],
            new TwoLeadPackage(), new Money(1));
        var part = bench.Place(twoGrounds, new Tie(NetValue.Z));
        var net = bench.AddNet();

        Assert.Throws<ArgumentException>(() => bench.Connect(part, "VCC", net));
        Assert.Throws<ArgumentException>(() => bench.Connect(part, "GND", net));
        Assert.Throws<ArgumentOutOfRangeException>(() => bench.Connect(part, 3, net));
    }

    [Fact]
    public void A_pin_is_wired_to_one_net()
    {
        var bench = new PartTestBench(seed: 1);
        var part = bench.Place(TestParts.TieData, new Tie(NetValue.Strong1));
        var first = bench.AddNet();
        var second = bench.AddNet();
        bench.Connect(part, "OUT", first);

        Assert.Throws<InvalidOperationException>(() => bench.Connect(part, "OUT", second));
    }

    [Fact]
    public void Time_cannot_go_back()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PartTestBench(seed: 1).Advance(-1));
    }

    private static List<ulong> Roll(ulong seed)
    {
        var bench = new PartTestBench(seed);
        var draws = new List<ulong>();
        bench.Place(TestParts.TriggerData, new Dice(draws));
        bench.Advance(20);
        return draws;
    }

    private sealed class PowerOnRecorder(List<string> calls) : IChip
    {
        public void OnPowerOn(IChipContext context) => calls.Add("power-on");

        public void OnInputsChanged(IChipContext context) => calls.Add("inputs-changed");

        public void OnScheduledEvent(IChipContext context, int eventId) { }
    }

    private sealed class PinReader : IChip
    {
        public NetValue LastRead { get; private set; } = NetValue.X;

        public void OnInputsChanged(IChipContext context) => LastRead = context.Read(1);

        public void OnScheduledEvent(IChipContext context, int eventId) { }
    }

    private sealed class PinToucher(int read = 1, int drive = 1) : IChip
    {
        public void OnInputsChanged(IChipContext context)
        {
            context.Read(read);
            context.Drive(drive, NetValue.Strong1);
        }

        public void OnScheduledEvent(IChipContext context, int eventId) { }
    }

    [Fact]
    public void An_instrument_writes_its_reading_which_the_bench_reads_back()
    {
        var bench = new PartTestBench(seed: 1);
        var input = bench.AddNet();
        var counter = bench.Place(TestParts.CounterData, new Counter());
        bench.Connect(counter, "IN", input);
        Assert.Equal([0.0, 0.0], bench.Reading(counter).ToArray());

        for (var edge = 0; edge < 3; edge++)
        {
            bench.Drive(input, NetValue.Strong1);
            bench.Drive(input, NetValue.Strong0);
        }
        bench.Drive(input, NetValue.Strong1);

        Assert.Equal([4.0, 1.0], bench.Reading(counter).ToArray());
        Assert.True(bench.Reading(bench.Place(TestParts.TieData, new Tie(NetValue.Strong0))).IsEmpty);
    }

    [Fact]
    public void A_control_operated_on_the_bench_reaches_the_chip_which_sees_its_grade()
    {
        var bench = new PartTestBench(seed: 1);
        var output = bench.AddNet();
        var chip = new Switch();
        var part = bench.Place(TestParts.SwitchData, chip, grade: "strong");
        bench.Connect(part, "OUT", output);
        Assert.Equal(NetValue.Strong0, bench.Read(output));

        bench.SetControl(part, "on", 1);
        Assert.Equal(NetValue.Strong1, bench.Read(output));
        Assert.Equal(1, bench.ControlValue(part, "on"));

        bench.SetControl(part, "on", 1);
        Assert.Equal([0], chip.ControlsChanged);
        Assert.Throws<ArgumentException>(() => bench.SetControl(part, "off", 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => bench.SetControl(part, "on", 2));
        Assert.Throws<ArgumentException>(() => bench.Place(TestParts.SwitchData, new Switch(), grade: "medium"));
    }

    [Fact]
    public void A_bench_that_models_supplies_powers_a_part_only_while_its_supply_is_right()
    {
        var bench = new PartTestBench(seed: 1, modelsSupplies: true);
        var (ground, vcc, output) = (bench.AddNet(), bench.AddNet(), bench.AddNet());
        var chip = new Switch();
        var part = bench.Place(TestParts.SwitchData, chip);
        bench.Connect(part, "GND", ground);
        bench.Connect(part, "VCC", vcc);
        bench.Connect(part, "OUT", output);

        Assert.False(bench.IsPowered(part));
        Assert.Equal(NetValue.Z, bench.Read(output));
        bench.SetControl(part, "on", 1);
        Assert.Empty(chip.ControlsChanged);

        bench.Drive(ground, NetValue.Strong0);
        bench.Drive(vcc, NetValue.Strong1);
        Assert.True(bench.IsPowered(part));
        Assert.Equal(NetValue.Weak1, bench.Read(output));

        bench.Drive(vcc, NetValue.Z);
        Assert.False(bench.IsPowered(part));
        Assert.Equal(NetValue.Z, bench.Read(output));
    }

    [Fact]
    public void A_resistor_with_no_chip_brings_a_level_weakly_to_the_net_on_its_other_lead()
    {
        var bench = new PartTestBench(seed: 1);
        var resistor = bench.Place(TestParts.ResistorData, chip: null);
        var (supply, pin) = (bench.AddNet(), bench.AddNet());
        bench.Connect(resistor, 1, supply);
        bench.Connect(resistor, 2, pin);

        bench.Drive(supply, NetValue.Strong1);
        Assert.Equal(NetValue.Weak1, bench.Read(pin));

        bench.Drive(pin, NetValue.Strong0);
        Assert.Equal((NetValue.Strong1, NetValue.Strong0), (bench.Read(supply), bench.Read(pin)));

        bench.Drive(pin, NetValue.Z);
        bench.Drive(supply, NetValue.Z);
        Assert.Equal((NetValue.Z, NetValue.Z), (bench.Read(supply), bench.Read(pin)));
    }

    [Fact]
    public void A_pressed_button_makes_the_nets_on_its_two_sides_one_and_its_paired_legs_are_always_joined()
    {
        var bench = new PartTestBench(seed: 1);
        var button = bench.Place(TestParts.ButtonData, chip: null);
        var nets = new BenchNet[4];
        for (var pin = 1; pin <= 4; pin++)
        {
            nets[pin - 1] = bench.AddNet();
            bench.Connect(button, pin, nets[pin - 1]);
        }
        bench.Drive(nets[0], NetValue.Strong0);

        Assert.Equal([NetValue.Strong0, NetValue.Z, NetValue.Z, NetValue.Strong0], nets.Select(bench.Read));

        bench.SetControl(button, "press", 1);
        Assert.Equal([NetValue.Strong0, NetValue.Strong0, NetValue.Strong0, NetValue.Strong0], nets.Select(bench.Read));

        bench.SetControl(button, "press", 0);
        Assert.Equal([NetValue.Strong0, NetValue.Z, NetValue.Z, NetValue.Strong0], nets.Select(bench.Read));
    }

    [Fact]
    public void A_chip_on_the_far_side_of_a_pressed_button_hears_the_change()
    {
        var bench = new PartTestBench(seed: 1);
        var button = bench.Place(TestParts.ButtonData, chip: null);
        var listener = new PinReader();
        var part = bench.Place(TestParts.TriggerData, listener);
        var (pressed, released) = (bench.AddNet(), bench.AddNet());
        bench.Connect(button, 1, pressed);
        bench.Connect(button, 2, released);
        bench.Connect(part, 1, released);
        bench.Drive(pressed, NetValue.Strong1);

        bench.SetControl(button, "press", 1);

        Assert.Equal(NetValue.Strong1, listener.LastRead);
    }

    [Fact]
    public void A_part_with_content_is_placed_erased_or_with_the_bytes_given_copied()
    {
        var bench = new PartTestBench(seed: 1);
        byte[] given = [0x01, 0x02, 0x03, 0x04];
        var erased = bench.Place(TestParts.TinyRomData, new TinyRom());
        var written = bench.Place(TestParts.TinyRomData, new TinyRom(), content: given);
        given[3] = 0xFF;
        var (a0, a1) = (bench.AddNet(), bench.AddNet());
        foreach (var part in new[] { erased, written })
        {
            bench.Connect(part, "A0", a0);
            bench.Connect(part, "A1", a1);
        }
        var erasedOut = bench.AddNet();
        var writtenOut = bench.AddNet();
        bench.Connect(erased, "D2", erasedOut);
        bench.Connect(written, "D2", writtenOut);

        bench.Drive(a0, NetValue.Strong1);
        bench.Drive(a1, NetValue.Strong1);

        // $A5 has D2 set; $04, the fourth byte as given before the test changed its array, too.
        Assert.Equal(NetValue.Strong1, bench.Read(erasedOut));
        Assert.Equal(NetValue.Strong1, bench.Read(writtenOut));
        bench.Drive(a1, NetValue.Strong0);
        Assert.Equal(NetValue.Strong1, bench.Read(erasedOut));
        Assert.Equal(NetValue.Strong0, bench.Read(writtenOut));
    }

    [Fact]
    public void Bytes_for_a_part_with_no_content_or_of_another_size_are_refused()
    {
        var bench = new PartTestBench(seed: 1);

        Assert.Throws<ArgumentException>(() => bench.Place(TestParts.TinyRomData, new TinyRom(), content: [1, 2, 3]));
        Assert.Throws<ArgumentException>(() => bench.Place(TestParts.InverterData, new Inverter(), content: [1]));
    }
}
