using RetroComputer.Modding;
using static RetroComputer.Simulation.Tests.CircuitBuilder;

namespace RetroComputer.Simulation.Tests;

/// <summary>
/// What the rules layer reads of the nets for the view: their numbering, with or without the power on,
/// each net's value, and how long it stayed at 1.
/// </summary>
public sealed class NetMapTests
{
    [Fact]
    public void A_circuit_compiled_without_power_numbers_its_nets_as_the_engine_does()
    {
        var divider = Circuits.DividerByTwo();
        var circuit = divider.Circuit.Build();
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit);

        var nets = new CircuitNets(circuit);

        Assert.Equal(engine.NetCount, nets.NetCount);
        foreach (var part in circuit.Parts)
        {
            for (var pin = 1; pin <= part.Data.Pins.Count; pin++)
                Assert.Equal(engine.NetOf(Pin(part.Id, pin)), nets.NetOf(Pin(part.Id, pin)));
        }
        Assert.Equal(engine.NetOf(divider.Q), nets.NetOf(divider.Q));
        Assert.Equal(-1, nets.NetOf(Hole(divider.Board, "a60")));
    }

    [Fact]
    public void Each_net_has_a_value_read_by_its_number()
    {
        var divider = Circuits.DividerByTwo();
        var engine = new SimulationEngine(seed: 1);
        engine.Load(divider.Circuit.Build());
        engine.Advance(3 * Clock.HalfPeriodNs);

        Assert.Equal(engine.Read(divider.Q), engine.ValueOfNet(engine.NetOf(divider.Q)));
        Assert.Equal(engine.Read(divider.Clock), engine.ValueOfNet(engine.NetOf(divider.Clock)));
    }

    [Fact]
    public void A_net_counts_the_time_it_stays_at_1()
    {
        var circuit = new CircuitBuilder();
        var clock = circuit.AddModule(TestParts.ClockData, new Clock());
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());
        var net = engine.NetOf(Pin(clock, 1));

        engine.Advance(Clock.HalfPeriodNs);
        Assert.Equal(0, engine.TimeAtOne(net));
        engine.Advance(200);
        Assert.Equal(200, engine.TimeAtOne(net));
        engine.Advance(Clock.HalfPeriodNs - 200 + Clock.HalfPeriodNs + 100);
        Assert.Equal(Clock.HalfPeriodNs + 100, engine.TimeAtOne(net));
    }

    [Fact]
    public void Time_at_1_starts_again_at_each_recompilation()
    {
        var circuit = new CircuitBuilder();
        circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong1));
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());
        engine.Advance(300);
        Assert.Equal(300, engine.TimeAtOne(0));

        engine.Load(circuit.Build());
        engine.Advance(50);

        Assert.Equal(50, engine.TimeAtOne(0));
    }
}
