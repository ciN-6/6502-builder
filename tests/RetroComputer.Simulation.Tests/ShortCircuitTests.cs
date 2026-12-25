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
    public void A_short_that_flickers_on_the_same_pin_is_reported_once()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var clock = circuit.AddModule(TestParts.ClockData, new Clock());
        var low = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong0));
        circuit.Wire(Pin(clock, 1), Hole(board, "a7"));
        circuit.Wire(Pin(low, 1), Hole(board, "e7"));
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());

        engine.Advance(1_000 * Clock.HalfPeriodNs);

        var report = Assert.Single(engine.Reports.ToArray());
        Assert.Equal((Clock.HalfPeriodNs, clock, 1), (report.Time, report.PartId, report.Pin));
        // Only the report is held back: the pin's conflicts are all counted.
        Assert.Equal(500 * Clock.HalfPeriodNs, engine.ConflictNanoseconds(clock, 1));
    }

    [Fact]
    public void A_pin_free_of_conflict_long_enough_raises_a_new_report()
    {
        const long Quiet = SimulationEngine.ShortCircuitQuietNanoseconds;
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        // In conflict from 1,000 to 2,000 ns, again after a pause 1 ns too short, then after one just long enough.
        var driver = circuit.AddModule(TestParts.ClockData, new Toggles(1_000, 2_000, Quiet + 1_999, Quiet + 3_000, 2 * Quiet + 3_000));
        var low = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong0));
        circuit.Wire(Pin(driver, 1), Hole(board, "a7"));
        circuit.Wire(Pin(low, 1), Hole(board, "e7"));
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());

        engine.Advance(3 * Quiet);

        Assert.Equal([1_000, 2 * Quiet + 3_000], engine.Reports.ToArray().Select(report => report.Time));
    }

    [Fact]
    public void Two_pins_in_conflict_each_raise_their_own_report()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var first = circuit.AddModule(TestParts.ClockData, new Clock());
        var second = circuit.AddModule(TestParts.ClockData, new Clock());
        foreach (var (driver, row) in new[] { (first, 7), (second, 9) })
        {
            circuit.Wire(Pin(driver, 1), Hole(board, $"a{row}"));
            circuit.Wire(Pin(circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong0)), 1), Hole(board, $"e{row}"));
        }
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());

        engine.Advance(10 * Clock.HalfPeriodNs);

        Assert.Equal([first, second], engine.Reports.ToArray().Select(report => report.PartId).Order());
    }

    [Fact]
    public void A_pin_that_comes_into_conflict_with_one_already_told_raises_its_own_report()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        // The driver is high from 1,000 to 2,000 and from 3,000 to 4,000, against a tie at low; a second tie joins before the second time.
        var high = circuit.AddModule(TestParts.ClockData, new Toggles(1_000, 2_000, 3_000, 4_000));
        var low = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong0));
        circuit.Wire(Pin(high, 1), Hole(board, "a7"));
        circuit.Wire(Pin(low, 1), Hole(board, "e7"));
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());
        engine.Advance(2_500);
        var third = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong0));
        circuit.Wire(Pin(third, 1), Hole(board, "b7"));
        engine.Load(circuit.Build());

        engine.Advance(2_500);

        Assert.Equal([(1_000L, high), (3_000L, third)], engine.Reports.ToArray().Select(report => (report.Time, report.PartId)));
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
