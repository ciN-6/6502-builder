using RetroComputer.Modding;
using static RetroComputer.Simulation.Tests.CircuitBuilder;

namespace RetroComputer.Simulation.Tests;

/// <summary>
/// Parts with no chip that join nets: a resistor, which brings a level weakly without merging its nets, and a
/// push-button, whose paired legs are always joined and whose two sides are one net while it is pressed.
/// </summary>
public sealed class PassiveTests
{
    private static readonly PartData ResistorData = new(
        "test.resistor", "test.part.resistor",
        [new(1, "1", PinKind.Passive), new(2, "2", PinKind.Passive)],
        new TwoLeadPackage(), new Money(1), resistors: [new ResistorData(1, 2, 1000)]);

    /// <summary>Legs 1 and 4 joined, and 2 and 3: across the groove, each pair on one column.</summary>
    private static readonly PartData ButtonData = new(
        "test.button", "test.part.button",
        [new(1, "1", PinKind.Passive), new(2, "2", PinKind.Passive), new(3, "3", PinKind.Passive), new(4, "4", PinKind.Passive)],
        new DipPackage(4, DipWidth.Narrow), new Money(1),
        controls: [new ControlData("press", "test.control.press", ControlKind.PushButton)],
        contacts: [new ContactData([1, 4]), new ContactData([2, 3]), new ContactData([1, 2], "press")]);

    /// <summary>
    /// A breadboard with a supply whose +5 V is on column 3's top strip, and an inverter at column 30 (A at f30,
    /// GND f31, Y e31, VCC e30), powered, its input wired to <paramref name="input"/>.
    /// </summary>
    private static (CircuitBuilder Circuit, int Board, Inverter Inverter) Bench(string input)
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var supply = circuit.AddModule(TestParts.SupplyData, new Supply());
        circuit.Wire(Pin(supply, 1), Hole(board, "a3"));
        circuit.Wire(Hole(board, "b3"), Hole(board, "a30"));
        circuit.Wire(Pin(supply, 2), Hole(board, "j31"));
        var inverter = new Inverter();
        circuit.AddDip(TestParts.InverterData, inverter, board, 30);
        circuit.Wire(Hole(board, input), Hole(board, "j30"));
        return (circuit, board, inverter);
    }

    [Fact]
    public void A_pull_up_gives_a_weak_1_that_a_strong_0_on_its_net_overcomes_and_its_two_nets_stay_apart()
    {
        var (circuit, board, _) = Bench(input: "a10");
        circuit.AddLeads(ResistorData, board, "c3", "c10");
        var engine = new SimulationEngine(seed: 1);

        engine.Load(circuit.Build());
        Assert.Equal(NetValue.Weak1, engine.Read(Hole(board, "e10")));
        Assert.Equal(NetValue.Strong0, engine.Read(Hole(board, "a31")));
        Assert.NotEqual(engine.NetOf(Hole(board, "a3")), engine.NetOf(Hole(board, "a10")));

        var low = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong0));
        circuit.Wire(Pin(low, 1), Hole(board, "d10"));
        engine.Load(circuit.Build());

        Assert.Equal((NetValue.Strong1, NetValue.Strong0, NetValue.Strong1),
            (engine.Read(Hole(board, "a3")), engine.Read(Hole(board, "e10")), engine.Read(Hole(board, "a31"))));
        Assert.Empty(engine.Reports.ToArray());
    }

    [Fact]
    public void Two_resistors_in_series_carry_a_weak_1_without_making_it_strong()
    {
        var (circuit, board, _) = Bench(input: "a9");
        circuit.AddLeads(ResistorData, board, "c3", "c6");
        circuit.AddLeads(ResistorData, board, "d6", "d9");
        var engine = new SimulationEngine(seed: 1);

        engine.Load(circuit.Build());

        Assert.Equal((NetValue.Weak1, NetValue.Weak1), (engine.Read(Hole(board, "a6")), engine.Read(Hole(board, "a9"))));
        Assert.Equal(NetValue.Strong0, engine.Read(Hole(board, "a31")));
    }

    [Fact]
    public void A_pressed_button_joins_its_two_sides_into_one_net_without_recompiling_and_chips_keep_their_state()
    {
        // The button at column 20: legs 1 (f20) and 4 (e20) on one side, 2 (f21) and 3 (e21) on the other.
        var (circuit, board, inverter) = Bench(input: "a21");
        var button = circuit.AddDip(ButtonData, null, board, 20);
        var low = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong0));
        circuit.Wire(Pin(low, 1), Hole(board, "a20"));
        circuit.AddLeads(ResistorData, board, "c3", "c21");
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());

        Assert.Equal(engine.NetOf(Hole(board, "a20")), engine.NetOf(Hole(board, "j20")));
        Assert.Equal((NetValue.Strong0, NetValue.Weak1, NetValue.Weak1),
            (engine.Read(Hole(board, "j20")), engine.Read(Hole(board, "a21")), engine.Read(Hole(board, "j21"))));
        Assert.Equal(NetValue.Strong0, engine.Read(Hole(board, "a31")));

        engine.SetControl(button, 0, 1);
        Assert.Equal((NetValue.Strong0, NetValue.Strong0), (engine.Read(Hole(board, "a21")), engine.Read(Hole(board, "j21"))));
        Assert.Equal(NetValue.Strong1, engine.Read(Hole(board, "a31")));
        Assert.Equal(0, engine.Now);

        engine.SetControl(button, 0, 0);
        Assert.Equal((NetValue.Weak1, NetValue.Strong0), (engine.Read(Hole(board, "a21")), engine.Read(Hole(board, "a31"))));
        Assert.Equal(1, inverter.PowerOnCalls);
        Assert.Empty(engine.Reports.ToArray());
    }

    [Fact]
    public void A_button_pressed_between_a_strong_1_and_a_strong_0_is_a_short_reported_again_only_after_a_pause()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var button = circuit.AddDip(ButtonData, null, board, 20);
        var high = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong1));
        var low = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong0));
        circuit.Wire(Pin(high, 1), Hole(board, "a20"));
        circuit.Wire(Pin(low, 1), Hole(board, "a21"));
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());

        engine.SetControl(button, 0, 1);
        Assert.Equal((NetValue.X, NetValue.X), (engine.Read(Hole(board, "j20")), engine.Read(Hole(board, "j21"))));
        Assert.Equal(high, Assert.Single(engine.Reports.ToArray()).PartId);
        engine.ClearReports();

        engine.SetControl(button, 0, 0);
        Assert.Equal((NetValue.Strong1, NetValue.Strong0), (engine.Read(Hole(board, "j20")), engine.Read(Hole(board, "j21"))));
        engine.SetControl(button, 0, 1);
        Assert.Empty(engine.Reports.ToArray());

        engine.SetControl(button, 0, 0);
        engine.Advance(SimulationEngine.ShortCircuitQuietNanoseconds);
        engine.SetControl(button, 0, 1);
        Assert.Single(engine.Reports.ToArray());
    }

    [Fact]
    public void A_button_placed_pressed_starts_with_its_sides_joined()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var low = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong0));
        circuit.Wire(Pin(low, 1), Hole(board, "a20"));
        var engine = new SimulationEngine(seed: 1);
        var parts = circuit.Build().Parts.ToList();
        parts.Add(new CircuitPart(10, ButtonData, null, [new(1, board, "f20"), new(2, board, "f21"), new(3, board, "e21"), new(4, board, "e20")], Controls: [1]));

        engine.Load(new Circuit(parts, circuit.Build().Wires));

        Assert.Equal(NetValue.Strong0, engine.Read(Hole(board, "a21")));
    }
}
