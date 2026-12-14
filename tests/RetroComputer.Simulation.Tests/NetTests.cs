using RetroComputer.Modding;
using static RetroComputer.Simulation.Tests.CircuitBuilder;

namespace RetroComputer.Simulation.Tests;

/// <summary>Nets form through a breadboard's strips and rails, wires and the holes pins are planted in.</summary>
public sealed class NetTests
{
    [Fact]
    public void A_strip_joins_its_five_holes_and_no_others()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var supply = circuit.AddModule(TestParts.SupplyData, new Supply());
        circuit.Wire(Pin(supply, 1), Hole(board, "a5"));

        var engine = Load(circuit);

        Assert.Equal(NetValue.Strong1, engine.Read(Hole(board, "e5")));
        Assert.Equal(NetValue.Z, engine.Read(Hole(board, "f5")));
        Assert.Equal(NetValue.Z, engine.Read(Hole(board, "a6")));
    }

    [Fact]
    public void A_rail_joins_its_holes_end_to_end()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var supply = circuit.AddModule(TestParts.SupplyData, new Supply());
        circuit.Wire(Pin(supply, 1), Hole(board, "tp1"));
        circuit.Wire(Pin(supply, 2), Hole(board, "bn1"));

        var engine = Load(circuit);

        Assert.Equal(NetValue.Strong1, engine.Read(Hole(board, "tp50")));
        Assert.Equal(NetValue.Strong0, engine.Read(Hole(board, "bn50")));
        Assert.Equal(NetValue.Z, engine.Read(Hole(board, "tn1")));
    }

    [Fact]
    public void Wires_join_strips_to_rails_and_to_each_other()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var supply = circuit.AddModule(TestParts.SupplyData, new Supply());
        circuit.Wire(Pin(supply, 2), Hole(board, "tn1"));
        circuit.Wire(Hole(board, "tn20"), Hole(board, "j30"));
        circuit.Wire(Hole(board, "f30"), Hole(board, "a40"));

        var engine = Load(circuit);

        Assert.Equal(NetValue.Strong0, engine.Read(Hole(board, "e40")));
        Assert.Equal(NetValue.Strong0, engine.Read(Pin(supply, 2)));
    }

    [Fact]
    public void A_pin_planted_in_a_hole_is_on_that_hole_s_strip()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var tie = circuit.AddDip(TestParts.TieDipData, new Tie(NetValue.Strong1), board, column: 12);

        var engine = Load(circuit);

        Assert.Equal(NetValue.Strong1, engine.Read(Hole(board, "j12")));
        Assert.Equal(NetValue.Z, engine.Read(Hole(board, "a12")));
        Assert.Equal(NetValue.Strong1, engine.Read(Pin(tie, 1)));
    }

    [Fact]
    public void Two_breadboards_are_joined_by_a_wire()
    {
        var circuit = new CircuitBuilder();
        var left = circuit.AddBreadboard();
        var right = circuit.AddBreadboard();
        var supply = circuit.AddModule(TestParts.SupplyData, new Supply());
        circuit.Wire(Pin(supply, 1), Hole(left, "tp1"));
        circuit.Wire(Hole(left, "tp50"), Hole(right, "tp1"));

        var engine = Load(circuit);

        Assert.Equal(NetValue.Strong1, engine.Read(Hole(right, "tp50")));
        Assert.Equal(NetValue.Z, engine.Read(Hole(right, "tn50")));
    }

    [Fact]
    public void A_wire_to_a_hole_the_board_does_not_have_is_refused()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        circuit.Wire(Hole(board, "a1"), Hole(board, "z99"));

        Assert.Throws<ArgumentException>(() => new SimulationEngine(seed: 1).Load(circuit.Build()));
    }

    private static SimulationEngine Load(CircuitBuilder circuit)
    {
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());
        return engine;
    }
}
