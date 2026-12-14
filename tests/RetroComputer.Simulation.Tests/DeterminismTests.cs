using static RetroComputer.Simulation.Tests.CircuitBuilder;

namespace RetroComputer.Simulation.Tests;

/// <summary>Same circuit, same seed, same number of events: the same state, on every machine and in every version.</summary>
public sealed class DeterminismTests
{
    private const ulong Seed = 0x6502;
    private const long RunNs = 100_000;

    /// <summary>
    /// The fingerprint of the state after the run, frozen. It changes only when the engine's behaviour
    /// does (the order of events, settling, noise, power-on): then every replay changes too.
    /// </summary>
    private const ulong FrozenFingerprint = 17_455_688_874_631_873_632;
    private const long FrozenEventCount = 11_110;

    [Fact]
    public void The_same_circuit_and_seed_give_a_frozen_state_fingerprint()
    {
        var engine = Run(Seed);

        Assert.Equal(FrozenEventCount, engine.EventCount);
        Assert.Equal(FrozenFingerprint, engine.StateFingerprint());
    }

    [Fact]
    public void Another_seed_gives_another_state()
    {
        Assert.NotEqual(Run(Seed).StateFingerprint(), Run(Seed + 1).StateFingerprint());
    }

    /// <summary>
    /// The divider by two, whose flip-flop powers on at a level drawn from the seed, beside a probe
    /// reading a floating strip, whose noise is drawn from the seed, and a clock jittering by the seed.
    /// </summary>
    private static SimulationEngine Run(ulong seed)
    {
        var divider = Circuits.DividerByTwo();
        var probe = divider.Circuit.AddModule(TestParts.ProbeData, new Probe());
        divider.Circuit.Wire(Pin(probe, 1), Hole(divider.Board, "a60"));
        var jittery = divider.Circuit.AddModule(TestParts.ClockData, new JitteryClock());
        divider.Circuit.Wire(Pin(jittery, 1), Hole(divider.Board, "j60"));
        var engine = new SimulationEngine(seed);
        engine.Load(divider.Circuit.Build());

        engine.Advance(RunNs);

        return engine;
    }
}
