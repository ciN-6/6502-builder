using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using static RetroComputer.Simulation.Tests.CircuitBuilder;

namespace RetroComputer.Simulation.Tests;

/// <summary>
/// A supply (a powered breadboard, a power module) is overloaded while a net it holds is held at the other level by a supply,
/// itself or another: it carries 3 A against a limit of 1 A, so it burns out after 0.5 simulated seconds. The chips on the net
/// lose their power meanwhile, and a burnt supply holds and drives nothing.
/// </summary>
public sealed class SupplyShortTests
{
    private const long Second = 1_000_000_000;
    private const long HalfSecond = Second / 2;

    /// <summary>An inverter planted across the groove of a powered breadboard (rows f and g), its input held low: Y is 1 while it is powered.</summary>
    private static int AddInverter(CircuitBuilder circuit, int board, int column)
    {
        var id = circuit.AddPlanted(TestParts.InverterData, new Inverter(), board,
            [$"g{column}", $"g{column + 1}", $"f{column + 1}", $"f{column}"]);
        circuit.Wire(Hole(board, $"tp{column}"), Hole(board, $"a{column}"));
        circuit.Wire(Hole(board, $"tn{column + 1}"), Hole(board, $"l{column + 1}"));
        circuit.Wire(Hole(board, $"tn{column + 2}"), Hole(board, $"l{column}"));
        return id;
    }

    private static NetValue Y(SimulationEngine engine, int board, int column) => engine.Read(Hole(board, $"a{column + 1}"));

    [Fact]
    public void A_plus_rail_joined_to_a_minus_rail_burns_a_powered_breadboard_out_after_half_a_second_to_the_nanosecond()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddPoweredBreadboard();
        circuit.Wire(Hole(board, "tp10"), Hole(board, "tn10"));
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());

        engine.Advance(HalfSecond - 1);
        Assert.False(engine.IsWholeBurnt(board));
        Assert.True(engine.SupplyOverload(board) is > 0.99 and < 1);

        engine.Advance(1);

        Assert.True(engine.IsWholeBurnt(board));
        Assert.Equal(1, engine.SupplyOverload(board));
        var burn = Assert.Single(engine.Reports.ToArray(), report => report.Kind == SimulationReportKind.SupplyBurnOut);
        Assert.Equal((board, HalfSecond), (burn.PartId, burn.Time));
    }

    [Fact]
    public void A_burnt_powered_breadboard_holds_its_rails_at_nothing_but_still_joins_its_holes()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddPoweredBreadboard();
        circuit.Wire(Hole(board, "tp10"), Hole(board, "tn10"));
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());
        engine.Advance(HalfSecond);

        Assert.Equal(NetValue.Z, engine.Read(Hole(board, "tp1")));
        Assert.Equal(NetValue.Z, engine.Read(Hole(board, "tn40")));
        Assert.Equal(engine.Read(Hole(board, "a5")), engine.Read(Hole(board, "f5")));
        engine.ClearReports();
        engine.Advance(10 * Second);
        Assert.Equal(0, engine.Reports.Length);
        Assert.False(engine.IsStopped);
    }

    [Fact]
    public void A_power_module_joined_the_wrong_way_to_a_powered_breadboard_burns_both_out_together()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddPoweredBreadboard();
        var module = circuit.AddPowerModule();
        circuit.Wire(Pin(module, 1), Hole(board, "tn1"));
        circuit.Wire(Pin(module, 2), Hole(board, "tp1"));
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());

        engine.Advance(HalfSecond - 1);
        Assert.False(engine.IsWholeBurnt(board));
        Assert.False(engine.IsWholeBurnt(module));
        Assert.Equal(1, engine.Visual(module, PowerModule.PowerLight));

        engine.Advance(1);

        Assert.True(engine.IsWholeBurnt(board));
        Assert.True(engine.IsWholeBurnt(module));
        Assert.Equal(0, engine.Visual(module, PowerModule.PowerLight));
        Assert.Equal(2, engine.Reports.ToArray().Count(report => report.Kind == SimulationReportKind.SupplyBurnOut));
    }

    [Fact]
    public void A_power_module_shorted_on_its_own_pins_through_a_wire_burns_out_after_half_a_second()
    {
        var circuit = new CircuitBuilder();
        var module = circuit.AddPowerModule();
        circuit.Wire(Pin(module, 1), Pin(module, 2));
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());

        engine.Advance(HalfSecond - 1);
        Assert.False(engine.IsWholeBurnt(module));
        engine.Advance(1);

        Assert.True(engine.IsWholeBurnt(module));
        Assert.Equal(NetValue.Z, engine.Read(Pin(module, 1)));
    }

    [Fact]
    public void Joined_the_right_way_nothing_burns()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddPoweredBreadboard();
        var module = circuit.AddPowerModule();
        var other = circuit.AddPoweredBreadboard();
        circuit.Wire(Pin(module, 1), Hole(board, "tp1"));
        circuit.Wire(Pin(module, 2), Hole(board, "tn1"));
        circuit.Wire(Hole(other, "tp1"), Hole(board, "bp1"));
        circuit.Wire(Hole(other, "tn1"), Hole(board, "bn1"));
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());

        engine.Advance(30 * Second);

        Assert.False(engine.IsWholeBurnt(board) || engine.IsWholeBurnt(module) || engine.IsWholeBurnt(other));
        Assert.Equal(0, engine.SupplyOverload(board));
        Assert.Equal(NetValue.Strong1, engine.Read(Hole(board, "tp1")));
        Assert.Equal(NetValue.Strong0, engine.Read(Hole(other, "tn50")));
    }

    [Fact]
    public void A_standard_breadboard_is_no_supply_and_never_burns()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var module = circuit.AddPowerModule();
        circuit.Wire(Pin(module, 1), Hole(board, "tp1"));
        circuit.Wire(Pin(module, 2), Hole(board, "tn1"));
        circuit.Wire(Hole(board, "tp9"), Hole(board, "tn9"));
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());

        engine.Advance(0);
        Assert.Equal(0, engine.SupplyOverload(board));
        engine.Advance(HalfSecond);

        Assert.False(engine.IsWholeBurnt(board));
        Assert.True(engine.IsWholeBurnt(module));
    }

    [Fact]
    public void The_chips_on_the_shorted_rails_lose_power_meanwhile_and_are_not_burnt()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddPoweredBreadboard();
        var inverter = AddInverter(circuit, board, 10);
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());
        Assert.Equal(NetValue.Strong1, Y(engine, board, 10));

        var bridge = circuit.Wire(Hole(board, "tp40"), Hole(board, "tn40"));
        engine.Load(circuit.Build());
        engine.Advance(HalfSecond - 1);
        Assert.Equal(NetValue.Z, Y(engine, board, 10));

        engine.Advance(1);
        circuit.RemoveWire(bridge);
        circuit.Burn(board);
        engine.Load(circuit.Build());
        engine.Advance(Second);

        // The supply burnt, so the rails hold nothing: the chip stays off, intact.
        Assert.Equal(NetValue.Z, Y(engine, board, 10));
        Assert.False(engine.IsWholeBurnt(inverter));
        Assert.Equal(0, engine.Damage(inverter));
        Assert.Equal(0, engine.Heat(inverter));
    }

    [Fact]
    public void The_chips_start_again_once_the_short_is_gone_and_a_power_module_powers_the_rails_of_the_burnt_board()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddPoweredBreadboard();
        var inverter = AddInverter(circuit, board, 10);
        circuit.Wire(Hole(board, "tp40"), Hole(board, "tn40"));
        circuit.Burn(board);
        var module = circuit.AddPowerModule();
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());
        engine.Advance(Second);
        Assert.Equal(NetValue.Z, Y(engine, board, 10));

        circuit.RemoveWire(circuit.Build().Wires.Single(wire => wire.From[0].Hole == "tp40").Id);
        circuit.Wire(Pin(module, 1), Hole(board, "tp2"));
        circuit.Wire(Pin(module, 2), Hole(board, "tn2"));
        engine.Load(circuit.Build());
        engine.Advance(Second);

        Assert.Equal(NetValue.Strong1, Y(engine, board, 10));
        Assert.False(engine.IsWholeBurnt(inverter));
        Assert.False(engine.IsWholeBurnt(module));
        Assert.Equal(0, engine.Damage(inverter));
    }

    [Fact]
    public void The_overload_never_goes_down_while_the_power_is_on_and_survives_a_recompilation()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddPoweredBreadboard();
        var bridge = circuit.Wire(Hole(board, "tp10"), Hole(board, "tn10"));
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());
        engine.Advance(HalfSecond / 2);
        var half = engine.SupplyOverload(board);
        Assert.Equal(0.5, half, 6);

        circuit.RemoveWire(bridge);
        engine.Load(circuit.Build());
        engine.Advance(Second);
        Assert.Equal(0.5, engine.SupplyOverload(board), 6);
        Assert.False(engine.IsWholeBurnt(board));

        circuit.Wire(Hole(board, "tp11"), Hole(board, "tn11"));
        engine.Load(circuit.Build());
        engine.Advance(HalfSecond / 2 - 1);
        Assert.False(engine.IsWholeBurnt(board));
        engine.Advance(1);
        Assert.True(engine.IsWholeBurnt(board));
    }

    [Fact]
    public void A_burnt_supply_in_the_circuit_given_holds_nothing_from_the_start()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddPoweredBreadboard();
        var module = circuit.AddPowerModule();
        circuit.Burn(board);
        circuit.Burn(module);
        circuit.Wire(Pin(module, 1), Hole(board, "tp1"));
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());
        engine.Advance(Second);

        Assert.Equal(NetValue.Z, engine.Read(Hole(board, "tp1")));
        Assert.Equal(0, engine.Visual(module, PowerModule.PowerLight));
        Assert.Equal(0, engine.Reports.Length);
    }

    [Fact]
    public void A_short_through_a_made_contact_burns_the_supplies_too()
    {
        var button = new PartData(
            "test.button", "test.part.button",
            [new(1, "A", PinKind.Passive), new(2, "B", PinKind.Passive)],
            new ModulePackage(2), new Money(1),
            controls: [new ControlData("press", "test.control.press", ControlKind.PushButton)],
            contacts: [new ContactData([1, 2], "press")]);
        var circuit = new CircuitBuilder();
        var board = circuit.AddPoweredBreadboard();
        var pushed = circuit.AddModule(button, new Probe());
        circuit.Wire(Pin(pushed, 1), Hole(board, "tp3"));
        circuit.Wire(Pin(pushed, 2), Hole(board, "tn3"));
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());
        engine.Advance(Second);
        Assert.False(engine.IsWholeBurnt(board));

        engine.SetControl(pushed, 0, 1);
        engine.Advance(HalfSecond - 1);
        Assert.False(engine.IsWholeBurnt(board));
        engine.Advance(1);

        Assert.True(engine.IsWholeBurnt(board));
    }

    [Fact]
    public void The_same_seed_and_build_burn_at_the_same_instant_and_the_same_fingerprint()
    {
        (long Time, ulong Fingerprint) Run(ulong seed)
        {
            var circuit = new CircuitBuilder();
            var board = circuit.AddPoweredBreadboard();
            var module = circuit.AddPowerModule();
            AddInverter(circuit, board, 10);
            circuit.Wire(Pin(module, 1), Hole(board, "tn1"));
            circuit.Wire(Pin(module, 2), Hole(board, "tp1"));
            var engine = new SimulationEngine(seed);
            engine.Load(circuit.Build());
            engine.Advance(2 * Second);
            return (engine.Reports.ToArray().Last(report => report.Kind == SimulationReportKind.SupplyBurnOut).Time, engine.StateFingerprint());
        }

        Assert.Equal(Run(7), Run(7));
        Assert.Equal(HalfSecond, Run(7).Time);
    }
}
