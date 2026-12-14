using RetroComputer.Modding;
using static RetroComputer.Simulation.Tests.CircuitBuilder;

namespace RetroComputer.Simulation.Tests;

/// <summary>Sources schedule their edges; after each, logic settles at once and levels follow.</summary>
public sealed class LevelTests
{
    [Fact]
    public void An_inverter_follows_a_clock_at_once()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var supply = circuit.AddModule(TestParts.SupplyData, new Supply());
        circuit.Wire(Pin(supply, 1), Hole(board, "bp1"));
        circuit.Wire(Pin(supply, 2), Hole(board, "bn1"));
        var clock = circuit.AddModule(TestParts.ClockData, new Clock());
        // An inverter at column 40: A f40, GND f41, Y e41, VCC e40.
        circuit.AddDip(TestParts.InverterData, new Inverter(), board, column: 40);
        circuit.Wire(Hole(board, "bp40"), Hole(board, "a40"));
        circuit.Wire(Hole(board, "bn41"), Hole(board, "j41"));
        circuit.Wire(Pin(clock, 1), Hole(board, "j40"));
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());

        Assert.Equal(NetValue.Strong1, engine.Read(Hole(board, "c41")));
        engine.Advance(Clock.HalfPeriodNs);
        Assert.Equal(NetValue.Strong1, engine.Read(Pin(clock, 1)));
        Assert.Equal(NetValue.Strong0, engine.Read(Hole(board, "c41")));
        Assert.Equal(Clock.HalfPeriodNs, engine.Now);
        engine.Advance(Clock.HalfPeriodNs - 1);
        Assert.Equal(NetValue.Strong0, engine.Read(Hole(board, "c41")));
        engine.Advance(1);
        Assert.Equal(NetValue.Strong1, engine.Read(Hole(board, "c41")));
    }

    [Fact]
    public void A_flip_flop_divides_the_clock_by_two()
    {
        var divider = Circuits.DividerByTwo();
        var engine = new SimulationEngine(seed: 3);
        engine.Load(divider.Circuit.Build());

        var levels = SampleQAfterEachRisingEdge(engine, divider, edges: 6);

        Assert.All(levels, level => Assert.True(level is NetValue.Strong0 or NetValue.Strong1));
        for (var i = 1; i < levels.Count; i++)
            Assert.NotEqual(levels[i - 1], levels[i]);
    }

    [Fact]
    public void Recompiling_while_running_keeps_the_state_of_a_flip_flop_left_in_place()
    {
        var undisturbed = Circuits.DividerByTwo();
        var reference = new SimulationEngine(seed: 7);
        reference.Load(undisturbed.Circuit.Build());
        var expected = SampleQAfterEachRisingEdge(reference, undisturbed, edges: 8);

        var edited = Circuits.DividerByTwo();
        var engine = new SimulationEngine(seed: 7);
        engine.Load(edited.Circuit.Build());
        var levels = SampleQAfterEachRisingEdge(engine, edited, edges: 3);
        edited.Circuit.Wire(Hole(edited.Board, "tp45"), Hole(edited.Board, "a50"));
        engine.Load(edited.Circuit.Build());
        Assert.Equal(levels[^1], engine.Read(edited.Q));
        levels.AddRange(SampleQAfterEachRisingEdge(engine, edited, edges: 5));

        Assert.Equal(expected, levels);
        Assert.Equal(NetValue.Strong1, engine.Read(Hole(edited.Board, "e50")));
    }

    [Fact]
    public void A_part_removed_while_running_stops_and_its_nets_follow()
    {
        var divider = Circuits.DividerByTwo();
        var engine = new SimulationEngine(seed: 3);
        engine.Load(divider.Circuit.Build());
        engine.Advance(4 * Clock.HalfPeriodNs);

        divider.Circuit.RemovePart(divider.Circuit.Build().Parts.Single(part => part.Data == TestParts.ClockData).Id);
        engine.Load(divider.Circuit.Build());
        var q = engine.Read(divider.Q);
        engine.Advance(10 * Clock.HalfPeriodNs);

        Assert.Equal(q, engine.Read(divider.Q));
    }

    /// <summary>Runs whole clock periods, reading Q once it has followed each rising edge.</summary>
    private static List<NetValue> SampleQAfterEachRisingEdge(SimulationEngine engine, Circuits.Divider divider, int edges)
    {
        var levels = new List<NetValue>();
        for (var edge = 0; edge < edges; edge++)
        {
            engine.Advance(2 * Clock.HalfPeriodNs);
            levels.Add(engine.Read(divider.Q));
        }
        return levels;
    }
}
