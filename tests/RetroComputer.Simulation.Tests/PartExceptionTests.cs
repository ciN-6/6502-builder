using RetroComputer.Modding;
using static RetroComputer.Simulation.Tests.CircuitBuilder;

namespace RetroComputer.Simulation.Tests;

/// <summary>A part's exception stops the engine cleanly and is reported with the mod, the part and the exception.</summary>
public sealed class PartExceptionTests
{
    [Fact]
    public void An_exception_in_a_scheduled_event_stops_the_engine_and_is_reported()
    {
        var thrower = new Thrower(nameof(IChip.OnScheduledEvent), atNs: 300);
        var (engine, id, _) = Run(thrower);

        engine.Advance(1_000);

        Assert.True(engine.IsStopped);
        Assert.Equal(300, engine.Now);
        var report = Assert.Single(engine.Reports.ToArray());
        Assert.Equal(SimulationReportKind.PartException, report.Kind);
        Assert.Equal(300, report.Time);
        Assert.Equal(id, report.PartId);
        Assert.Equal(new PartFault("test", "test.thrower", id, thrower.Thrown), report.Fault);
        Assert.Equal(report.Fault, engine.Fault);
    }

    [Fact]
    public void A_stopped_engine_advances_no_further()
    {
        var thrower = new Thrower(nameof(IChip.OnScheduledEvent), atNs: 300);
        var (engine, _, _) = Run(thrower);
        engine.Advance(1_000);
        var events = engine.EventCount;

        engine.Advance(10_000);

        Assert.Equal(300, engine.Now);
        Assert.Equal(events, engine.EventCount);
        Assert.Equal(1, thrower.ScheduledEventCalls);
        Assert.Single(engine.Reports.ToArray());
    }

    [Theory]
    [InlineData(nameof(IChip.OnPowerOn))]
    [InlineData(nameof(IChip.OnInputsChanged))]
    public void An_exception_while_loading_stops_the_engine_instead_of_throwing(string where)
    {
        var (engine, id, _) = Run(new Thrower(where));

        Assert.True(engine.IsStopped);
        Assert.Equal(id, engine.Fault!.PartId);
        Assert.Equal(0, engine.Now);
    }

    private static (SimulationEngine Engine, int ThrowerId, int ClockId) Run(Thrower thrower)
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var clock = circuit.AddModule(TestParts.ClockData, new Clock());
        circuit.Wire(Pin(clock, 1), Hole(board, "a1"));
        var id = circuit.AddModule(TestParts.ThrowerData, thrower);
        circuit.Wire(Pin(id, 1), Hole(board, "a2"));
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());
        return (engine, id, clock);
    }
}
