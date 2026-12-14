using RetroComputer.Modding;
using static RetroComputer.Simulation.Tests.CircuitBuilder;

namespace RetroComputer.Simulation.Tests;

/// <summary>What a chip reads of a net that does not settle, or that no one drives.</summary>
public sealed class SettlingTests
{
    [Fact]
    public void An_unstable_combinational_loop_goes_X_without_stopping_the_engine()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var supply = circuit.AddModule(TestParts.SupplyData, new Supply());
        circuit.Wire(Pin(supply, 1), Hole(board, "tp1"));
        circuit.Wire(Pin(supply, 2), Hole(board, "tn1"));
        // An inverter at column 10 (A f10, GND f11, Y e11, VCC e10), its output wired back to its input.
        var inverter = new Inverter();
        circuit.AddDip(TestParts.InverterData, inverter, board, column: 10);
        circuit.Wire(Hole(board, "tp10"), Hole(board, "a10"));
        circuit.Wire(Hole(board, "tn11"), Hole(board, "j11"));
        circuit.Wire(Hole(board, "a11"), Hole(board, "j10"));
        var clock = circuit.AddModule(TestParts.ClockData, new Clock());
        circuit.Wire(Pin(clock, 1), Hole(board, "a40"));
        var engine = new SimulationEngine(seed: 1);

        engine.Load(circuit.Build());
        engine.Advance(4 * Clock.HalfPeriodNs);

        Assert.Equal(NetValue.X, engine.Read(Hole(board, "b11")));
        // Cut at the settling limit: the inverter powers on in the second round, once the supply drives the rails.
        Assert.InRange(inverter.InputsChangedCalls, SimulationEngine.MaxSettlingRounds - 2, SimulationEngine.MaxSettlingRounds);
        Assert.Equal(4 * Clock.HalfPeriodNs, engine.Now);
        Assert.Equal(4, engine.EventCount);
    }

    [Fact]
    public void A_floating_input_reads_noise_drawn_from_the_seed()
    {
        var reads = ProbeAFloatingInput(seed: 11);

        Assert.All(reads, read => Assert.True(read is NetValue.Weak0 or NetValue.Weak1, $"{read}"));
        Assert.Contains(NetValue.Weak0, reads);
        Assert.Contains(NetValue.Weak1, reads);
        Assert.Equal(reads, ProbeAFloatingInput(seed: 11));
        Assert.NotEqual(reads, ProbeAFloatingInput(seed: 12));
    }

    [Fact]
    public void A_floating_net_reads_Z_from_outside()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        circuit.AddDip(TestParts.TieDipData, new Tie(NetValue.Z), board, column: 3);
        var engine = new SimulationEngine(seed: 1);

        engine.Load(circuit.Build());

        Assert.Equal(NetValue.Z, engine.Read(Hole(board, "j3")));
    }

    private static List<NetValue> ProbeAFloatingInput(ulong seed)
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var probe = new Probe();
        var id = circuit.AddModule(TestParts.ProbeData, probe);
        circuit.Wire(Pin(id, 1), Hole(board, "a1"));
        var engine = new SimulationEngine(seed);
        engine.Load(circuit.Build());

        engine.Advance(64 * Probe.PeriodNs);

        return probe.Reads;
    }
}
