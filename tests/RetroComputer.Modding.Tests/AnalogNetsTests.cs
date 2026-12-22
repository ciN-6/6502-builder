namespace RetroComputer.Modding.Tests;

/// <summary>The rule that gives analog nets their voltages, from what drives them and the links between them.</summary>
public sealed class AnalogNetsTests
{
    private const int High = 0, Low = 1;
    private const double OneMillivolt = 0.001;

    [Fact]
    public void Two_resistors_between_the_rails_divide_the_supply()
    {
        // An analog pin on net 2, 1 kΩ to 5 V and 2.2 kΩ to 0 V.
        var nets = new Bench(3, [Resistor(High, 2, 1000), Resistor(2, Low, 2200)], analogPins: [2]);

        Assert.Equal(5 * 2200 / 3200.0, nets.Volts(2), OneMillivolt);
        Assert.Equal((5, 0), (nets.Volts(High), nets.Volts(Low)));
    }

    [Theory]
    [InlineData(1_000, 4_700, 10_000)]
    [InlineData(10_000, 15, 10_000)]
    [InlineData(1_000_000, 1, 1_000_000)]
    public void Two_analog_nets_joined_by_a_resistor_settle_whatever_its_ratio_to_the_others(double top, double middle, double bottom)
    {
        var nets = new Bench(4, [Resistor(High, 2, top), Resistor(2, 3, middle), Resistor(3, Low, bottom)], analogPins: [2, 3]);

        var amperes = 5 / (top + middle + bottom);
        Assert.Equal(5 - amperes * top, nets.Volts(2), OneMillivolt);
        Assert.Equal(amperes * bottom, nets.Volts(3), OneMillivolt);
    }

    [Fact]
    public void Resistors_in_a_loop_settle_on_the_right_voltages()
    {
        // A Wheatstone bridge: 1 k and 2 k on one side, 3 k and 1 k on the other, 500 Ω across.
        var nets = new Bench(4,
            [Resistor(High, 2, 1000), Resistor(2, Low, 2000), Resistor(High, 3, 3000), Resistor(3, Low, 1000), Resistor(2, 3, 500)],
            analogPins: [2, 3]);

        // Kirchhoff on each net: what comes in by its three resistors adds up to nothing.
        var (a, b) = (nets.Volts(2), nets.Volts(3));
        Assert.Equal(0, (5 - a) / 1000 - a / 2000 + (b - a) / 500, 1e-7);
        Assert.Equal(0, (5 - b) / 3000 - b / 1000 + (a - b) / 500, 1e-7);
    }

    [Fact]
    public void A_source_element_pulls_its_net_to_its_voltage_through_its_conductance_and_may_change()
    {
        var nets = new Bench(3, [Resistor(2, Low, 1000)], sources: [new AnalogSource(2, 1 / 3000.0, 4)]);
        Assert.Equal(1, nets.Volts(2), OneMillivolt);

        nets.Nets.SetSource(0, 1 / 1000.0, 5);
        nets.Solve();

        Assert.Equal(2.5, nets.Volts(2), OneMillivolt);
        Assert.Throws<ArgumentOutOfRangeException>(() => nets.Nets.SetSource(0, -1, 5));
    }

    [Theory]
    [InlineData(High, Low, 3.0 / 230)] // 5 V less its threshold of 2, over 220 + 10 Ω.
    [InlineData(Low, High, 0)]
    public void A_one_way_element_lets_current_through_from_anode_to_cathode_only(int from, int to, double amperes)
    {
        var led = new OneWayElementData(1, 2, 2, 10);
        var anodeSide = new Bench(3, [Resistor(from, 2, 220), OneWay(2, to)]);
        var cathodeSide = new Bench(3, [OneWay(from, 2), Resistor(2, to, 220)]);

        Assert.Equal(amperes, led.CurrentAt(anodeSide.Volts(2), anodeSide.Volts(to)), 1e-6);
        Assert.Equal(amperes, led.CurrentAt(cathodeSide.Volts(from), cathodeSide.Volts(2)), 1e-6);
    }

    [Fact]
    public void A_one_way_element_under_its_threshold_changes_nothing()
    {
        // A divider at 1.9 V drives it: not enough for 2 V.
        var nets = new Bench(3, [Resistor(High, 2, 3100), Resistor(2, Low, 1900), OneWay(2, Low)]);

        Assert.Equal(1.9, nets.Volts(2), OneMillivolt);
        Assert.Equal(0, new OneWayElementData(1, 2, 2, 10).CurrentAt(nets.Volts(2), 0));
    }

    [Fact]
    public void One_way_elements_in_series_and_side_by_side_share_the_current()
    {
        // Two in series, then two side by side, each time through 1 kΩ.
        var series = new Bench(4, [Resistor(High, 2, 1000), OneWay(2, 3), OneWay(3, Low)]);
        var parallel = new Bench(3, [Resistor(High, 2, 1000), OneWay(2, Low), OneWay(2, Low)]);
        var between = new Bench(4, [Resistor(High, 2, 10_000), OneWay(2, 3), OneWay(2, 3), OneWay(3, 2), Resistor(3, Low, 10_000)]);

        Assert.Equal(5 - 1.0 / 1020 * 1000, series.Volts(2), OneMillivolt);
        Assert.Equal(2 + 3.0 / 1005 * 5, parallel.Volts(2), OneMillivolt);
        Assert.Equal(5 - 3.0 / 20_005 * 10_000, between.Volts(2), OneMillivolt);
        Assert.Equal(3.0 / 20_005 * 10_000, between.Volts(3), OneMillivolt);
    }

    [Theory]
    [InlineData(1.49, NetValue.Weak0)]
    [InlineData(1.51, NetValue.X)]
    [InlineData(3.49, NetValue.X)]
    [InlineData(3.51, NetValue.Weak1)]
    public void A_digital_input_reads_0_under_1_5_V_1_above_3_5_V_and_X_between(double volts, NetValue value)
    {
        var nets = new Bench(3, [], sources: [new AnalogSource(2, 0.001, volts)]);

        Assert.Equal(value, nets.Value(2));
    }

    [Fact]
    public void A_strong_output_gives_way_in_volts_behind_its_internal_resistance_and_keeps_its_level()
    {
        var nets = new Bench(3, [OneWay(2, Low)]);
        nets.Drive(2, NetValue.Strong1, ohms: 50);

        Assert.Equal(5 - 3.0 / 60 * 50, nets.Volts(2), OneMillivolt);
        Assert.Equal(NetValue.Strong1, nets.Value(2));
    }

    [Fact]
    public void A_net_nothing_drives_floats_at_0_V()
    {
        var nets = new Bench(4, [OneWay(2, High), Resistor(2, 3, 1000)]);

        Assert.Equal((NetValue.Z, 0.0), (nets.Value(2), nets.Volts(2)));
        Assert.Equal((NetValue.Z, 0.0), (nets.Value(3), nets.Volts(3)));
    }

    [Fact]
    public void A_loop_that_floats_settles_and_follows_what_reaches_it_through_a_one_way_element()
    {
        // Two resistors side by side between 2 and 3: in the air, then fed by an LED from 5 V.
        var floating = new Bench(4, [Resistor(2, 3, 15), Resistor(2, 3, 11_000)], analogPins: [2, 3]);
        var fed = new Bench(4, [Resistor(2, 3, 15), Resistor(2, 3, 11_000), OneWay(High, 2)]);

        Assert.Equal((NetValue.Z, 0.0), (floating.Value(3), floating.Volts(3)));
        Assert.InRange(floating.Nets.PassCount, 1, 10);
        Assert.Equal((3, 3), (Math.Round(fed.Volts(2), 3), Math.Round(fed.Volts(3), 3)));
    }

    [Fact]
    public void Resistors_and_made_contacts_carry_analog_and_open_contacts_do_not()
    {
        // 2 is analog, 3 behind a resistor, 4 behind a contact, 5 behind a resistor further, 6 alone.
        var nets = new Bench(7, [Resistor(2, 3, 1000), new NetLink(3, 4, NetLinkKind.Contact), Resistor(4, 5, 1000)], analogPins: [2]);

        Assert.Equal([false, false, true, true, false, false, false], nets.Analog());
        nets.Links.SetClosed(1, true);
        nets.Nets.FindAnalogNets();
        Assert.Equal([false, false, true, true, true, true, false], nets.Analog());
        nets.Links.SetClosed(1, false);
        nets.Nets.FindAnalogNets();
        Assert.Equal([false, false, true, true, false, false, false], nets.Analog());
    }

    [Fact]
    public void A_made_contact_gives_its_two_nets_one_voltage()
    {
        var nets = new Bench(4, [Resistor(High, 2, 1000), Resistor(3, Low, 1000), new NetLink(2, 3, NetLinkKind.Contact)], analogPins: [2, 3]);
        Assert.Equal((5, 0), (Math.Round(nets.Volts(2), 3), Math.Round(nets.Volts(3), 3)));

        nets.Links.SetClosed(2, true);
        nets.Nets.FindAnalogNets();
        nets.Solve();

        Assert.Equal((2.5, 2.5), (Math.Round(nets.Volts(2), 3), Math.Round(nets.Volts(3), 3)));
    }

    /// <summary>
    /// A ring of 1 Ω resistors that hangs from the rails by 100 MΩ takes far more than the passes allowed to settle: the
    /// calculation stops there, and says the same thing each time.
    /// </summary>
    [Fact]
    public void Nets_that_do_not_settle_stop_at_the_last_pass_with_the_same_result_each_time()
    {
        static double[] Run()
        {
            var nets = new Bench(5,
                [Resistor(High, 2, 1e8), Resistor(2, 3, 1), Resistor(3, 4, 1), Resistor(4, 2, 1), Resistor(3, Low, 1e8)], analogPins: [2, 3, 4]);
            return [nets.Volts(2), nets.Volts(3), nets.Volts(4), nets.Nets.PassCount];
        }

        var first = Run();

        Assert.Equal(AnalogNets.MaxPasses, first[3]);
        Assert.All(first[..3], volts => Assert.InRange(volts, 0, 5));
        Assert.Equal(first, Run());
    }

    [Fact]
    public void A_resistor_with_no_resistance_and_a_source_on_no_net_are_refused()
    {
        Assert.Throws<ArgumentException>(() => new AnalogNets(new NetLinks(2, [new NetLink(0, 1, NetLinkKind.Resistor)]), [], [0]));
        Assert.Throws<ArgumentException>(() => new AnalogNets(new NetLinks(2, []), [new AnalogSource(2, 1, 1)], []));
    }

    private static NetLink Resistor(int first, int second, double ohms) => new(first, second, NetLinkKind.Resistor, ohms);

    /// <summary>An LED: 2 V, 10 Ω.</summary>
    private static NetLink OneWay(int anode, int cathode) => new(anode, cathode, NetLinkKind.OneWay, 10, 2);

    /// <summary>Nets whose first two a supply holds at 5 V and 0 V.</summary>
    private sealed class Bench
    {
        private readonly NetDrivers[] _drivers;
        private readonly NetSources[] _outputs;

        public Bench(int count, NetLink[] links, AnalogSource[]? sources = null, int[]? analogPins = null)
        {
            Links = new NetLinks(count, links);
            Nets = new AnalogNets(Links, sources ?? [], analogPins ?? []);
            _drivers = new NetDrivers[count];
            _outputs = new NetSources[count];
            Drive(High, NetValue.Strong1);
            Drive(Low, NetValue.Strong0);
        }

        public NetLinks Links { get; }

        public AnalogNets Nets { get; }

        public void Drive(int net, NetValue value, double ohms = 0)
        {
            _drivers[net].Add(value);
            _outputs[net].Add(value, ohms);
            Solve();
        }

        public void Solve()
        {
            for (var net = 0; net < _drivers.Length; net++)
            {
                if (Nets.IsAnalog(net))
                    Assert.Contains(net, Nets.Solve(net, _outputs).ToArray());
            }
        }

        public bool[] Analog() => [.. Enumerable.Range(0, _drivers.Length).Select(Nets.IsAnalog)];

        public double Volts(int net) => Nets.IsAnalog(net) ? Nets.Volts(net) : AnalogNets.NominalVolts(_drivers[net].Value);

        public NetValue Value(int net) => Nets.Value(net, _drivers[net]);
    }
}
