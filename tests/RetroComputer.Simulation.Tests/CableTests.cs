using RetroComputer.Modding;
using static RetroComputer.Simulation.Tests.CircuitBuilder;

namespace RetroComputer.Simulation.Tests;

/// <summary>A wire with several conductors joins plug <c>i</c> of one end to plug <c>i</c> of the other, each in its own net.</summary>
public sealed class CableTests
{
    [Fact]
    public void Each_conductor_carries_its_own_net_and_never_its_neighbours()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var supply = circuit.AddModule(TestParts.SupplyData, new Supply());
        circuit.Cable([Pin(supply, 1), Pin(supply, 2)], [Hole(board, "a5"), Hole(board, "a6")]);

        var engine = Load(circuit);

        Assert.Equal(NetValue.Strong1, engine.Read(Hole(board, "e5")));
        Assert.Equal(NetValue.Strong0, engine.Read(Hole(board, "e6")));
    }

    [Fact]
    public void A_cable_is_symmetric_and_a_flipped_far_end_still_joins_plug_i_to_plug_i()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var supply = circuit.AddModule(TestParts.SupplyData, new Supply());
        // Plug 1 of the far end is at a8, plug 2 at a7: the row runs the other way.
        circuit.Cable([Hole(board, "a8"), Hole(board, "a7")], [Pin(supply, 1), Pin(supply, 2)]);

        var engine = Load(circuit);

        Assert.Equal(NetValue.Strong1, engine.Read(Hole(board, "e8")));
        Assert.Equal(NetValue.Strong0, engine.Read(Hole(board, "e7")));
    }

    [Fact]
    public void A_row_along_one_strip_shorts_its_conductors()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var supply = circuit.AddModule(TestParts.SupplyData, new Supply());
        circuit.Cable([Pin(supply, 1), Pin(supply, 2)], [Hole(board, "a5"), Hole(board, "b5")]);

        var nets = new CircuitNets(circuit.Build());

        Assert.Equal(nets.NetOf(Pin(supply, 1)), nets.NetOf(Pin(supply, 2)));
    }

    [Fact]
    public void Conductors_on_separate_strips_stay_in_separate_nets()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var supply = circuit.AddModule(TestParts.SupplyData, new Supply());
        circuit.Cable([Pin(supply, 1), Pin(supply, 2)], [Hole(board, "a5"), Hole(board, "a6")]);

        var nets = new CircuitNets(circuit.Build());

        Assert.NotEqual(nets.NetOf(Pin(supply, 1)), nets.NetOf(Pin(supply, 2)));
        Assert.Equal(nets.NetOf(Pin(supply, 1)), nets.NetOf(Hole(board, "c5")));
    }

    [Fact]
    public void A_cable_whose_ends_have_different_numbers_of_plugs_is_refused()
    {
        Assert.Throws<ArgumentException>(() => new CircuitWire(1, [Pin(1, 1), Pin(1, 2)], [Pin(2, 1)]));
        Assert.Throws<ArgumentException>(() => new CircuitWire(1, [], []));
    }

    private static SimulationEngine Load(CircuitBuilder circuit)
    {
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());
        return engine;
    }
}
