using RetroComputer.Modding;
using static RetroComputer.Simulation.Tests.CircuitBuilder;

namespace RetroComputer.Simulation.Tests;

/// <summary>Two strong drivers that disagree give X and a short circuit, reported once, at the transition.</summary>
public sealed class ShortCircuitTests
{
    [Fact]
    public void Two_opposed_strong_outputs_give_X_and_one_report()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var high = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong1));
        var low = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong0));
        circuit.Wire(Pin(high, 1), Hole(board, "a7"));
        circuit.Wire(Pin(low, 1), Hole(board, "e7"));
        var engine = new SimulationEngine(seed: 1);

        engine.Load(circuit.Build());
        engine.Advance(1_000_000);

        Assert.Equal(NetValue.X, engine.Read(Hole(board, "c7")));
        var report = Assert.Single(engine.Reports.ToArray());
        Assert.Equal(SimulationReportKind.ShortCircuit, report.Kind);
        Assert.Equal(0, report.Time);
        Assert.Equal(high, report.PartId);
        Assert.Equal(1, report.Pin);
    }

    [Fact]
    public void A_short_is_reported_each_time_it_starts_and_not_while_it_lasts()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var clock = circuit.AddModule(TestParts.ClockData, new Clock());
        var low = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong0));
        circuit.Wire(Pin(clock, 1), Hole(board, "a7"));
        circuit.Wire(Pin(low, 1), Hole(board, "e7"));
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());

        engine.Advance(6 * Clock.HalfPeriodNs);

        Assert.Equal(
            [Clock.HalfPeriodNs, 3 * Clock.HalfPeriodNs, 5 * Clock.HalfPeriodNs],
            engine.Reports.ToArray().Select(report => report.Time));
        Assert.Equal(NetValue.Strong0, engine.Read(Hole(board, "c7")));
    }

    [Fact]
    public void A_short_that_lasts_through_a_recompilation_is_not_reported_again()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var high = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong1));
        var low = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong0));
        circuit.Wire(Pin(high, 1), Hole(board, "a7"));
        circuit.Wire(Pin(low, 1), Hole(board, "e7"));
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());
        engine.ClearReports();

        circuit.Wire(Hole(board, "b7"), Hole(board, "a20"));
        engine.Load(circuit.Build());
        engine.Advance(1_000);

        Assert.Equal(0, engine.Reports.Length);
        Assert.Equal(NetValue.X, engine.Read(Hole(board, "e20")));
    }

    [Fact]
    public void A_strong_driver_against_a_weak_one_is_no_short()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var high = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong1));
        var pullDown = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Weak0));
        circuit.Wire(Pin(high, 1), Hole(board, "a7"));
        circuit.Wire(Pin(pullDown, 1), Hole(board, "e7"));
        var engine = new SimulationEngine(seed: 1);

        engine.Load(circuit.Build());

        Assert.Equal(NetValue.Strong1, engine.Read(Hole(board, "c7")));
        Assert.Equal(0, engine.Reports.Length);
    }
}
