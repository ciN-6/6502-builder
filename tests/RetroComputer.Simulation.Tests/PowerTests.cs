using RetroComputer.Modding;
using static RetroComputer.Simulation.Tests.CircuitBuilder;

namespace RetroComputer.Simulation.Tests;

/// <summary>
/// A chip runs only while its supply pins are at the right level: its power pins at 1, its ground pins
/// at 0. Off, its outputs are released; at power-on its state comes from the seed.
/// </summary>
public sealed class PowerTests
{
    // An inverter planted at column 10: A f10, GND f11, Y e11, VCC e10.
    private const int Column = 10;

    [Fact]
    public void A_chip_whose_supply_is_not_wired_is_off_and_drives_nothing()
    {
        var (circuit, board, inverter) = InverterOnPoweredBoard();
        circuit.Wire(Hole(board, "tn5"), Hole(board, "j10"));

        var engine = Load(circuit);

        Assert.Equal(NetValue.Z, engine.Read(Hole(board, "a11")));
        Assert.Equal(0, inverter.PowerOnCalls);
        Assert.Equal(0, inverter.InputsChangedCalls);
    }

    [Fact]
    public void Wiring_its_supply_powers_the_chip_on()
    {
        var (circuit, board, inverter) = InverterOnPoweredBoard();
        circuit.Wire(Hole(board, "tn5"), Hole(board, "j10"));
        var engine = Load(circuit);

        circuit.Wire(Hole(board, "tp10"), Hole(board, "a10"));
        circuit.Wire(Hole(board, "tn11"), Hole(board, "j11"));
        engine.Load(circuit.Build());

        Assert.Equal(1, inverter.PowerOnCalls);
        Assert.Equal(NetValue.Strong1, engine.Read(Hole(board, "a11")));
    }

    [Fact]
    public void Pulling_a_supply_wire_switches_the_chip_off()
    {
        var (circuit, board, inverter) = InverterOnPoweredBoard();
        circuit.Wire(Hole(board, "tn5"), Hole(board, "j10"));
        var vcc = circuit.Wire(Hole(board, "tp10"), Hole(board, "a10"));
        circuit.Wire(Hole(board, "tn11"), Hole(board, "j11"));
        var engine = Load(circuit);
        Assert.Equal(NetValue.Strong1, engine.Read(Hole(board, "a11")));

        circuit.RemoveWire(vcc);
        engine.Load(circuit.Build());

        Assert.Equal(NetValue.Z, engine.Read(Hole(board, "a11")));
    }

    [Fact]
    public void A_supply_pin_at_the_wrong_level_keeps_the_chip_off()
    {
        var (circuit, board, inverter) = InverterOnPoweredBoard();
        circuit.Wire(Hole(board, "tn5"), Hole(board, "j10"));
        circuit.Wire(Hole(board, "tn10"), Hole(board, "a10"));
        circuit.Wire(Hole(board, "tn11"), Hole(board, "j11"));

        var engine = Load(circuit);

        Assert.Equal(NetValue.Z, engine.Read(Hole(board, "a11")));
        Assert.Equal(0, inverter.PowerOnCalls);
    }

    [Fact]
    public void An_event_scheduled_before_power_off_is_not_delivered()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var supply = circuit.AddModule(TestParts.SupplyData, new Supply());
        circuit.Wire(Pin(supply, 1), Hole(board, "tp1"));
        circuit.Wire(Pin(supply, 2), Hole(board, "tn1"));
        // A flip-flop at column 20: D f20, CLK f21, GND f22, Q e22, VCC e20; D tied to 1, CLK to a tie we swap.
        circuit.AddDip(TestParts.FlipFlopData, new FlipFlop(), board, column: 20);
        var vcc = circuit.Wire(Hole(board, "tp20"), Hole(board, "a20"));
        circuit.Wire(Hole(board, "tn22"), Hole(board, "j22"));
        circuit.Wire(Hole(board, "tp21"), Hole(board, "j20"));
        var low = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong0));
        var clockWire = circuit.Wire(Pin(low, 1), Hole(board, "j21"));
        var engine = Load(circuit);

        // A rising edge on CLK schedules Q; the power goes before Q follows.
        circuit.RemoveWire(clockWire);
        circuit.Wire(Hole(board, "tp30"), Hole(board, "j21"));
        engine.Load(circuit.Build());
        circuit.RemoveWire(vcc);
        engine.Load(circuit.Build());
        engine.Advance(FlipFlop.DelayNs * 2);

        Assert.Equal(NetValue.Z, engine.Read(Hole(board, "a22")));
    }

    [Fact]
    public void At_power_on_a_chip_s_state_comes_from_the_seed()
    {
        var levels = new List<NetValue>();
        for (ulong seed = 1; seed <= 32; seed++)
            levels.Add(FlipFlopLevelAtPowerOn(seed));

        Assert.Contains(NetValue.Strong0, levels);
        Assert.Contains(NetValue.Strong1, levels);
        Assert.Equal(levels, Enumerable.Range(1, 32).Select(seed => FlipFlopLevelAtPowerOn((ulong)seed)));
    }

    private static NetValue FlipFlopLevelAtPowerOn(ulong seed)
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var supply = circuit.AddModule(TestParts.SupplyData, new Supply());
        circuit.Wire(Pin(supply, 1), Hole(board, "tp1"));
        circuit.Wire(Pin(supply, 2), Hole(board, "tn1"));
        circuit.AddDip(TestParts.FlipFlopData, new FlipFlop(), board, column: 20);
        circuit.Wire(Hole(board, "tp20"), Hole(board, "a20"));
        circuit.Wire(Hole(board, "tn22"), Hole(board, "j22"));
        circuit.Wire(Hole(board, "tn21"), Hole(board, "j21"));

        var engine = new SimulationEngine(seed);
        engine.Load(circuit.Build());
        return engine.Read(Hole(board, "a22"));
    }

    /// <summary>A breadboard with a supply on its top rails (+ on tp, − on tn) and an inverter at <see cref="Column"/>, nothing else wired.</summary>
    private static (CircuitBuilder Circuit, int Board, Inverter Inverter) InverterOnPoweredBoard()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var supply = circuit.AddModule(TestParts.SupplyData, new Supply());
        circuit.Wire(Pin(supply, 1), Hole(board, "tp1"));
        circuit.Wire(Pin(supply, 2), Hole(board, "tn1"));
        var inverter = new Inverter();
        circuit.AddDip(TestParts.InverterData, inverter, board, Column);
        return (circuit, board, inverter);
    }

    private static SimulationEngine Load(CircuitBuilder circuit)
    {
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());
        return engine;
    }
}
