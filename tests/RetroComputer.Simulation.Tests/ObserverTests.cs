using RetroComputer.Modding;

namespace RetroComputer.Simulation.Tests;

/// <summary>A validation watches its interface part through an observer the engine calls after the part's chip.</summary>
public sealed class ObserverTests
{
    [Fact]
    public void An_observer_sees_the_part_s_reading_after_each_call_to_its_chip_at_the_simulated_time()
    {
        var engine = new SimulationEngine(seed: 1);
        engine.Load(ClockAndCounter());
        var observer = new Recorder();
        var seen = engine.Observe(2, observer);
        Assert.NotNull(seen);
        var before = seen.Reading[0];

        engine.Advance(4 * Clock.HalfPeriodNs);

        // The clock rose at 500 and 1500, fell at 1000 and 2000: the counter's chip was called at each edge.
        Assert.Equal([(500, before + 1), (1000, before + 1), (1500, before + 2), (2000, before + 2)], observer.Calls);
        Assert.Null(engine.Observe(3, observer));
    }

    [Fact]
    public void An_observer_reads_a_floating_pin_as_Z_and_draws_nothing_from_the_seed()
    {
        var watched = new SimulationEngine(seed: 9);
        var unwatched = new SimulationEngine(seed: 9);
        var circuit = new Circuit(
            [new CircuitPart(1, TestParts.ClockData, new Clock()), new CircuitPart(2, TestParts.EdgeCounterData, new EdgeCounter()), new CircuitPart(3, TestParts.ProbeData, new Probe())],
            [new CircuitWire(1, CircuitPoint.AtPin(1, 1), CircuitPoint.AtPin(2, 1))]);
        watched.Load(circuit);
        unwatched.Load(new Circuit(
            [new CircuitPart(1, TestParts.ClockData, new Clock()), new CircuitPart(2, TestParts.EdgeCounterData, new EdgeCounter()), new CircuitPart(3, TestParts.ProbeData, new Probe())],
            [new CircuitWire(1, CircuitPoint.AtPin(1, 1), CircuitPoint.AtPin(2, 1))]));
        var observer = new Recorder(readPin: 1);
        watched.Observe(3, observer);
        watched.Observe(2, observer);

        watched.Advance(3000);
        unwatched.Advance(3000);

        Assert.Contains(NetValue.Z, observer.Pins);
        Assert.Equal(unwatched.StateFingerprint(), watched.StateFingerprint());
    }

    [Fact]
    public void An_observer_of_a_part_with_no_chip_is_called_when_one_of_its_nets_changes()
    {
        var engine = new SimulationEngine(seed: 1);
        engine.Load(new Circuit(
            [new CircuitPart(1, TestParts.ClockData, new Clock()), new CircuitPart(2, TestParts.ProbeData, Chip: null)],
            [new CircuitWire(1, CircuitPoint.AtPin(1, 1), CircuitPoint.AtPin(2, 1))]));
        var observer = new Recorder(readPin: 1);
        engine.Observe(2, observer);

        engine.Advance(2 * Clock.HalfPeriodNs);

        Assert.Equal([NetValue.Strong1, NetValue.Strong0], observer.Pins);
    }

    [Fact]
    public void An_observer_drives_the_part_s_pins_as_its_chip_would()
    {
        var engine = new SimulationEngine(seed: 1);
        engine.Load(new Circuit(
            [new CircuitPart(1, TestParts.ClockData, new Clock()), new CircuitPart(2, TestParts.FlipFlopData, Chip: null), new CircuitPart(3, TestParts.ProbeData, new Probe())],
            [new CircuitWire(1, CircuitPoint.AtPin(1, 1), CircuitPoint.AtPin(2, 2)), new CircuitWire(2, CircuitPoint.AtPin(2, 4), CircuitPoint.AtPin(3, 1))]));
        engine.Observe(2, new Driver());

        engine.Advance(Clock.HalfPeriodNs);

        Assert.Equal(NetValue.Strong1, engine.Read(CircuitPoint.AtPin(3, 1)));
    }

    private static Circuit ClockAndCounter() => new(
        [new CircuitPart(1, TestParts.ClockData, new Clock()), new CircuitPart(2, TestParts.EdgeCounterData, new EdgeCounter())],
        [new CircuitWire(1, CircuitPoint.AtPin(1, 1), CircuitPoint.AtPin(2, 1))]);

    private sealed class Recorder(int readPin = 0) : IPartObserver
    {
        public List<(long Time, double Reading)> Calls { get; } = [];

        public List<NetValue> Pins { get; } = [];

        public void Observe(IObservedPart part)
        {
            if (readPin > 0)
                Pins.Add(part.Read(readPin));
            else
                Calls.Add((part.Now, part.Reading[0]));
        }
    }

    /// <summary>Drives Q of the flip-flop's package high once its CLK has risen.</summary>
    private sealed class Driver : IPartObserver
    {
        public void Observe(IObservedPart part)
        {
            if (part.Read(2).IsHigh())
                part.Drive(4, NetValue.Strong1);
        }
    }
}
