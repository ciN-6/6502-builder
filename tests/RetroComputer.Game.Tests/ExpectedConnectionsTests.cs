using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Game.Tests;

/// <summary>
/// The expected connections of a tech and the states they give the pins of a figure, from the Topology's Nets alone.
/// The Topologies are made by hand: parts and the Nets their pins are on.
/// </summary>
public sealed class ExpectedConnectionsTests
{
    private const string Cpu = "t.cpu";
    private const string Rom = "t.rom";
    private const string Power = "t.power";

    private const int Vdd = 1, Resb = 2, Phi2 = 3, Be = 4, Sob = 5, D0 = 6, Gnd = 7, Nc = 8;

    private static readonly int[] CpuPins = [Vdd, Resb, Phi2, Be, Sob, D0, Gnd, Nc];

    private static ExpectedPin Pin(string pin, params ExpectedLink[] all) => new(PinRef.Parse(pin), all);

    private static ExpectedLink Link(string? through, params string[] to) => new([.. to.Select(ConnectionTarget.Parse)], through);

    private static readonly ExpectedConnections Expected = new(
        PinRef.Parse("t.power/1"), PinRef.Parse("t.power/2"),
        [
            Pin("t.cpu/1", Link(null, "+")),
            Pin("t.cpu/2", Link("t.resistor", "+"), Link("t.button", "-")),
            Pin("t.cpu/3", Link(null, "t.other/1")),
            Pin("t.cpu/4", Link(null, "+")),
            Pin("t.cpu/5", Link(null, "+")),
            Pin("t.cpu/6", Link("t.resistor", "t.arduino/1")),
            Pin("t.cpu/7", Link(null, "-")),
            Pin("t.rom/1", Link(null, "-", "t.nand/3", "t.hc00/3", "t.hc00/6")),
        ]);

    /// <summary>A build made by hand: parts, and which pins are joined together.</summary>
    private sealed class Layout
    {
        private readonly List<(string PartId, int[] Nets, PartStanding Standing)> _parts = [];
        private int _nextNet;

        public int Add(string partId, int pins, PartStanding standing = PartStanding.Installed)
        {
            _parts.Add((partId, [.. Enumerable.Repeat(-1, pins)], standing));
            return _parts.Count - 1;
        }

        /// <summary>Joins pins (part index, pin number) on one Net, merging the Nets they are on already.</summary>
        public Layout Join(params (int Part, int Pin)[] pins)
        {
            var existing = pins.Select(pin => _parts[pin.Part].Nets[pin.Pin - 1]).Where(net => net >= 0).Distinct().ToList();
            var target = existing.Count > 0 ? existing[0] : _nextNet++;
            foreach (var part in _parts)
            {
                for (var i = 0; i < part.Nets.Length; i++)
                {
                    if (existing.Contains(part.Nets[i]))
                        part.Nets[i] = target;
                }
            }
            foreach (var (part, pin) in pins)
                _parts[part].Nets[pin - 1] = target;
            return this;
        }

        public Topology Topology() => new(
            1,
            [.. _parts.Select((part, index) => new TopologyPart(
                new PlacedPart(index + 1, part.PartId, null, default, []),
                new PartData(part.PartId, part.PartId, [.. Enumerable.Range(1, part.Nets.Length).Select(pin => new PinData(pin, $"P{pin}", PinKind.Passive))],
                    new ModulePackage(part.Nets.Length), default),
                [.. part.Nets], [], 0, 0, part.Standing))],
            [],
            _nextNet);

        public IReadOnlyDictionary<int, PinState> Evaluate(string partId = Cpu, IReadOnlyCollection<int>? pins = null, ExpectedConnections? expected = null) =>
            ExpectedConnectionsEvaluator.Evaluate(expected ?? Expected, Topology(), partId, pins ?? (partId == Cpu ? CpuPins : [1]));
    }

    /// <summary>A power module, joined or not to the rails, and a CPU on the empty build.</summary>
    private static (Layout Layout, int Cpu, int Power) Build()
    {
        var layout = new Layout();
        var cpu = layout.Add(Cpu, 8);
        var power = layout.Add(Power, 2);
        return (layout, cpu, power);
    }

    [Fact]
    public void A_pin_is_yellow_then_green_then_red_then_yellow_again_as_it_is_joined_rightly_wrongly_and_unplugged()
    {
        var (layout, cpu, power) = Build();
        Assert.Equal(PinState.Pending, layout.Evaluate()[Vdd]);

        layout.Join((cpu, Vdd), (power, 1));
        Assert.Equal(PinState.Right, layout.Evaluate()[Vdd]);

        layout.Join((cpu, Vdd), (power, 2));
        Assert.Equal(PinState.Wrong, layout.Evaluate()[Vdd]);

        var unplugged = new Layout();
        unplugged.Add(Cpu, 8);
        unplugged.Add(Power, 2);
        Assert.Equal(PinState.Pending, unplugged.Evaluate()[Vdd]);
    }

    [Fact]
    public void Nothing_placed_leaves_every_pin_yellow()
    {
        var states = new Layout().Evaluate();

        Assert.Equal(CpuPins, states.Keys);
        Assert.All(states.Values, state => Assert.Equal(PinState.Pending, state));
    }

    [Fact]
    public void Parts_that_are_not_installed_do_not_count()
    {
        var layout = new Layout();
        var cpu = layout.Add(Cpu, 8, PartStanding.Pending);
        var power = layout.Add(Power, 2);
        layout.Join((cpu, Vdd), (power, 1));

        Assert.Equal(PinState.Pending, layout.Evaluate()[Vdd]);
    }

    [Fact]
    public void RESB_with_its_resistor_only_stays_yellow_and_turns_green_with_the_button_too()
    {
        var (layout, cpu, power) = Build();
        var resistor = layout.Add("t.resistor", 2);
        var button = layout.Add("t.button", 2);
        layout.Join((power, 1), (resistor, 1)).Join((cpu, Resb), (resistor, 2));
        Assert.Equal(PinState.Pending, layout.Evaluate()[Resb]);

        layout.Join((cpu, Resb), (button, 1)).Join((button, 2), (power, 2));
        Assert.Equal(PinState.Right, layout.Evaluate()[Resb]);
    }

    [Fact]
    public void RESB_stays_green_with_a_foreign_pin_on_its_net()
    {
        var (layout, cpu, power) = Build();
        var resistor = layout.Add("t.resistor", 2);
        var button = layout.Add("t.button", 2);
        var via = layout.Add("t.via", 1);
        layout.Join((power, 1), (resistor, 1)).Join((cpu, Resb), (resistor, 2), (button, 1), (via, 1)).Join((button, 2), (power, 2));

        Assert.Equal(PinState.Right, layout.Evaluate()[Resb]);
    }

    [Fact]
    public void The_button_is_one_part_with_its_two_legs_on_two_Nets_whether_pressed_or_not()
    {
        // The Topology never holds the contacts a control makes: pressed or released, it is this very Topology.
        var (layout, cpu, power) = Build();
        var resistor = layout.Add("t.resistor", 2);
        var button = layout.Add("t.button", 2);
        layout.Join((power, 1), (resistor, 1)).Join((cpu, Resb), (resistor, 2), (button, 1)).Join((button, 2), (power, 2));

        Assert.Equal(PinState.Right, layout.Evaluate()[Resb]);
    }

    [Fact]
    public void D0_on_the_Arduino_with_no_resistor_is_yellow_and_green_once_the_resistor_is_in()
    {
        var layout = new Layout();
        var cpu = layout.Add(Cpu, 8);
        var arduino = layout.Add("t.arduino", 2);
        layout.Join((cpu, D0), (arduino, 1));
        Assert.Equal(PinState.Pending, layout.Evaluate()[D0]);

        var withResistor = new Layout();
        var cpu2 = withResistor.Add(Cpu, 8);
        var arduino2 = withResistor.Add("t.arduino", 2);
        var resistor = withResistor.Add("t.resistor", 2);
        withResistor.Join((cpu2, D0), (resistor, 1)).Join((resistor, 2), (arduino2, 1));
        Assert.Equal(PinState.Right, withResistor.Evaluate()[D0]);
    }

    [Fact]
    public void BE_and_SOB_on_a_plus_rail_not_joined_to_the_power_module_stay_yellow_though_they_touch()
    {
        var (layout, cpu, power) = Build();
        layout.Join((cpu, Be), (cpu, Sob));

        var states = layout.Evaluate();
        Assert.Equal(PinState.Pending, states[Be]);
        Assert.Equal(PinState.Pending, states[Sob]);

        layout.Join((cpu, Be), (power, 1));
        states = layout.Evaluate();
        Assert.Equal(PinState.Right, states[Be]);
        Assert.Equal(PinState.Right, states[Sob]);
    }

    [Fact]
    public void PHI2_stays_green_when_another_part_joins_its_net_and_turns_red_on_a_foreign_pin_alone()
    {
        var layout = new Layout();
        var cpu = layout.Add(Cpu, 8);
        var other = layout.Add("t.other", 1);
        var stray = layout.Add("t.stray", 1);
        var arduino = layout.Add("t.arduino", 2);
        layout.Join((cpu, Phi2), (arduino, 1));
        Assert.Equal(PinState.Wrong, layout.Evaluate()[Phi2]);

        layout.Join((cpu, Phi2), (other, 1));
        Assert.Equal(PinState.Right, layout.Evaluate()[Phi2]);

        layout.Join((cpu, Phi2), (stray, 1));
        Assert.Equal(PinState.Right, layout.Evaluate()[Phi2]);
    }

    [Fact]
    public void Plus_and_minus_together_are_red_for_every_pin_on_that_net()
    {
        var (layout, cpu, power) = Build();
        layout.Join((cpu, Vdd), (cpu, Gnd), (power, 1), (power, 2));

        var states = layout.Evaluate();
        Assert.Equal(PinState.Wrong, states[Vdd]);
        Assert.Equal(PinState.Wrong, states[Gnd]);
    }

    [Fact]
    public void A_pin_expecting_plus_is_red_on_minus_and_a_pin_through_a_resistor_is_red_on_a_rail()
    {
        var (layout, cpu, power) = Build();
        layout.Join((cpu, Vdd), (power, 2)).Join((cpu, Resb), (power, 1));

        var states = layout.Evaluate();
        Assert.Equal(PinState.Wrong, states[Vdd]);
        Assert.Equal(PinState.Wrong, states[Resb]);
    }

    [Fact]
    public void Touching_a_different_pin_of_the_same_chip_is_red_for_both_and_an_undeclared_one_too()
    {
        var (layout, cpu, power) = Build();
        layout.Join((cpu, Vdd), (power, 1), (cpu, Gnd));
        var states = layout.Evaluate();
        Assert.Equal(PinState.Wrong, states[Vdd]);
        Assert.Equal(PinState.Wrong, states[Gnd]);

        var other = new Layout();
        var cpu2 = other.Add(Cpu, 8);
        var power2 = other.Add(Power, 2);
        other.Join((cpu2, Vdd), (power2, 1), (cpu2, Nc));
        Assert.Equal(PinState.Wrong, other.Evaluate()[Vdd]);
        Assert.Equal(PinState.Pending, other.Evaluate()[Nc]);
    }

    [Fact]
    public void A_detour_through_another_rail_or_row_gives_the_same_result()
    {
        // Joined by a Net that is as long as the player makes it: only the Net matters.
        var direct = new Layout();
        var cpuA = direct.Add(Cpu, 8);
        var powerA = direct.Add(Power, 2);
        direct.Join((cpuA, Vdd), (powerA, 1));

        var detour = new Layout();
        var cpuB = detour.Add(Cpu, 8);
        var powerB = detour.Add(Power, 2);
        var rail = detour.Add("t.rail", 3);
        detour.Join((cpuB, Vdd), (rail, 1)).Join((rail, 2), (rail, 3), (powerB, 1)).Join((rail, 1), (rail, 2));

        Assert.Equal(direct.Evaluate()[Vdd], detour.Evaluate()[Vdd]);
        Assert.Equal(PinState.Right, detour.Evaluate()[Vdd]);
    }

    [Fact]
    public void CE_is_green_at_minus_then_at_a_single_NAND_output_then_at_a_74HC00_output_and_never_red_between()
    {
        var layout = new Layout();
        var rom = layout.Add(Rom, 2);
        var power = layout.Add(Power, 2);
        layout.Join((rom, 1), (power, 2));
        Assert.Equal(PinState.Right, layout.Evaluate(Rom)[1]);

        var nand = new Layout();
        var rom2 = nand.Add(Rom, 2);
        var gate = nand.Add("t.nand", 3);
        nand.Join((rom2, 1), (gate, 3));
        Assert.Equal(PinState.Right, nand.Evaluate(Rom)[1]);

        var quad = new Layout();
        var rom3 = quad.Add(Rom, 2);
        var chip = quad.Add("t.hc00", 6);
        quad.Join((rom3, 1), (chip, 6));
        Assert.Equal(PinState.Right, quad.Evaluate(Rom)[1]);

        var elsewhere = new Layout();
        var rom4 = elsewhere.Add(Rom, 2);
        var chip4 = elsewhere.Add("t.hc00", 6);
        elsewhere.Join((rom4, 1), (chip4, 5));
        Assert.Equal(PinState.Wrong, elsewhere.Evaluate(Rom)[1]);
    }

    [Fact]
    public void An_undeclared_pin_stays_yellow_whatever_is_joined_to_it()
    {
        var (layout, cpu, power) = Build();
        var stray = layout.Add("t.stray", 1);
        layout.Join((cpu, Nc), (power, 1), (power, 2), (stray, 1));

        Assert.Equal(PinState.Pending, layout.Evaluate()[Nc]);
    }

    [Fact]
    public void A_pin_the_figure_does_not_highlight_is_not_in_the_answer()
    {
        var (layout, _, _) = Build();

        Assert.Equal([Vdd], layout.Evaluate(pins: [Vdd]).Keys);
    }

    [Fact]
    public void With_several_copies_the_figure_follows_the_one_with_the_most_green_pins_and_the_first_on_a_tie()
    {
        var layout = new Layout();
        var first = layout.Add(Cpu, 8);
        var second = layout.Add(Cpu, 8);
        var power = layout.Add(Power, 2);
        layout.Join((power, 1), (second, Vdd), (second, Be)).Join((power, 2), (second, Gnd)).Join((first, Vdd), (power, 1));

        var states = layout.Evaluate();
        Assert.Equal(PinState.Right, states[Be]);
        Assert.Equal(PinState.Right, states[Gnd]);

        var tie = new Layout();
        var a = tie.Add(Cpu, 8);
        var b = tie.Add(Cpu, 8);
        var p = tie.Add(Power, 2);
        tie.Join((p, 1), (a, Vdd), (b, Sob));
        Assert.Equal(PinState.Right, tie.Evaluate()[Vdd]);
        Assert.Equal(PinState.Pending, tie.Evaluate()[Sob]);
    }

    [Fact]
    public void Pins_of_the_same_copy_that_are_expected_to_touch_are_not_red()
    {
        var expected = new ExpectedConnections(
            PinRef.Parse("t.power/1"), PinRef.Parse("t.power/2"),
            [Pin("t.cpu/1", Link(null, "t.cpu/2")), Pin("t.cpu/2", Link(null, "t.cpu/1"))]);
        var layout = new Layout();
        var cpu = layout.Add(Cpu, 8);
        layout.Join((cpu, 1), (cpu, 2));

        var states = layout.Evaluate(expected: expected, pins: [1, 2]);
        Assert.Equal(PinState.Right, states[1]);
        Assert.Equal(PinState.Right, states[2]);
    }

    [Fact]
    public void Two_pins_of_one_copy_that_may_each_go_to_either_rail_are_right_on_one_each_and_wrong_on_the_same_one()
    {
        // A capacitor has no polarity: either leg on plus, the other on minus.
        var expected = new ExpectedConnections(
            PinRef.Parse("t.power/1"), PinRef.Parse("t.power/2"),
            [Pin("t.cap/1", Link(null, "+", "-")), Pin("t.cap/2", Link(null, "+", "-"))]);

        foreach (var (first, second) in new[] { (1, 2), (2, 1) })
        {
            var layout = new Layout();
            var cap = layout.Add("t.cap", 2);
            var power = layout.Add(Power, 2);
            layout.Join((cap, 1), (power, first)).Join((cap, 2), (power, second));
            var states = layout.Evaluate("t.cap", [1, 2], expected);
            Assert.Equal(PinState.Right, states[1]);
            Assert.Equal(PinState.Right, states[2]);
        }

        foreach (var rail in new[] { 1, 2 })
        {
            var layout = new Layout();
            var cap = layout.Add("t.cap", 2);
            var power = layout.Add(Power, 2);
            layout.Join((cap, 1), (cap, 2), (power, rail));
            var states = layout.Evaluate("t.cap", [1, 2], expected);
            Assert.Equal(PinState.Wrong, states[1]);
            Assert.Equal(PinState.Wrong, states[2]);
        }
    }

    // ---- The model. ----

    [Theory]
    [InlineData("core.w65c02s/8", "core.w65c02s", 8)]
    [InlineData("a.b-c/40", "a.b-c", 40)]
    public void A_pin_reads_as_a_part_id_a_slash_and_a_number(string text, string part, int pin) =>
        Assert.Equal(new PinRef(part, pin), PinRef.Parse(text));

    [Fact]
    public void Pins_of_one_chip_that_both_accept_the_minus_rail_are_right_together_on_it_whatever_else_each_accepts()
    {
        // The EEPROM's CE accepts the minus rail or a gate's output; its GND and OE accept the minus rail only.
        var expected = new ExpectedConnections(
            PinRef.Parse("t.power/1"), PinRef.Parse("t.power/2"),
            [
                Pin("t.rom/1", Link(null, "-", "t.nand/1")),
                Pin("t.rom/2", Link(null, "-")),
                Pin("t.rom/3", Link(null, "+")),
            ]);
        var layout = new Layout();
        var rom = layout.Add(Rom, 3);
        var power = layout.Add(Power, 2);
        layout.Join((rom, 1), (power, 2)).Join((rom, 2), (power, 2));
        var states = layout.Evaluate(Rom, [1, 2, 3], expected);

        Assert.Equal(PinState.Right, states[1]);
        Assert.Equal(PinState.Right, states[2]);

        // CE joined to the plus rail through the same net as GND: wrong, and GND wrong with it (a net with both rails).
        layout.Join((rom, 1), (power, 1));
        states = layout.Evaluate(Rom, [1, 2, 3], expected);
        Assert.Equal(PinState.Wrong, states[1]);
        Assert.Equal(PinState.Wrong, states[2]);
    }

    [Fact]
    public void A_pin_with_no_connection_declared_still_makes_a_pin_that_shares_a_rail_with_it_wrong()
    {
        var expected = new ExpectedConnections(
            PinRef.Parse("t.power/1"), PinRef.Parse("t.power/2"),
            [Pin("t.rom/1", Link(null, "-", "t.nand/1")), Pin("t.rom/2", Link(null, "+"))]);
        var layout = new Layout();
        var rom = layout.Add(Rom, 3);
        var power = layout.Add(Power, 2);
        layout.Join((rom, 1), (power, 2)).Join((rom, 3), (power, 2));

        Assert.Equal(PinState.Wrong, layout.Evaluate(Rom, [1], expected)[1]);
    }

    [Theory]
    [InlineData("core.w65c02s")]
    [InlineData("core.w65c02s/0")]
    [InlineData("core.w65c02s/x")]
    [InlineData("/3")]
    public void A_text_that_is_not_a_pin_is_refused(string text) =>
        Assert.Throws<ArgumentException>(() => PinRef.Parse(text));

    [Fact]
    public void A_link_without_an_alternative_a_pin_without_a_link_and_a_declaration_without_pins_are_refused()
    {
        Assert.Throws<ArgumentException>(() => new ExpectedLink([]));
        Assert.Throws<ArgumentException>(() => new ExpectedPin(PinRef.Parse("t.cpu/1"), []));
        Assert.Throws<ArgumentException>(() => new ExpectedConnections(PinRef.Parse("t.power/1"), PinRef.Parse("t.power/2"), []));
    }

    [Fact]
    public void A_pin_declared_twice_is_refused()
    {
        var pin = Pin("t.cpu/1", Link(null, "+"));

        Assert.Throws<ArgumentException>(() => new ExpectedConnections(PinRef.Parse("t.power/1"), PinRef.Parse("t.power/2"), [pin, pin]));
    }

    [Fact]
    public void A_figure_with_no_pins_to_color_still_answers_with_an_empty_map()
    {
        Assert.Empty(new Layout().Evaluate(pins: []));
    }
}
