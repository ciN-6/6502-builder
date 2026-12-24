using RetroComputer.Modding;
using static RetroComputer.Simulation.Tests.CircuitBuilder;

namespace RetroComputer.Simulation.Tests;

/// <summary>
/// The Heat of a chip (a part in a DIP package with outputs): a gauge from 0 to 1 towards 4 per pin in conflict, 10 simulated
/// seconds to burn out for one pin in permanent conflict, one chip burnt among those that reach 1 together, and a burnt chip
/// that is inert.
/// </summary>
public sealed class HeatTests
{
    private const long Second = 1_000_000_000;

    /// <summary>A DIP with an output and an input: OUT, IN, GND, VCC.</summary>
    private static readonly PartData ChipData = new(
        "test.hot-chip", "test.part.hot-chip",
        [new(1, "OUT", PinKind.PushPull), new(2, "IN", PinKind.Input), new(3, "GND", PinKind.Ground), new(4, "VCC", PinKind.Power)],
        new DipPackage(4, DipWidth.Narrow), new Money(1));

    /// <summary>Drives OUT with a level, counts what it hears and asks for an event every millisecond.</summary>
    private sealed class Loud(NetValue level) : IChip
    {
        public int Inputs { get; private set; }

        public int Events { get; private set; }

        public void OnPowerOn(IChipContext context) => context.Schedule(1_000_000, 0);

        public void OnInputsChanged(IChipContext context)
        {
            Inputs++;
            context.Drive(1, level);
        }

        public void OnScheduledEvent(IChipContext context, int eventId)
        {
            Events++;
            context.Schedule(1_000_000, 0);
        }
    }

    /// <summary>Drives a strong 1 for <see cref="OnNs"/> of each <see cref="PeriodNs"/>.</summary>
    private sealed class Pulse(long onNs) : IChip
    {
        public const long PeriodNs = 10_000_000;

        public void OnPowerOn(IChipContext context)
        {
            context.Drive(1, NetValue.Strong1);
            context.Schedule(onNs, 0);
        }

        public void OnInputsChanged(IChipContext context) { }

        public void OnScheduledEvent(IChipContext context, int eventId)
        {
            context.Drive(1, eventId == 0 ? NetValue.Z : NetValue.Strong1);
            context.Schedule(eventId == 0 ? PeriodNs - onNs : onNs, 1 - eventId);
        }
    }

    /// <summary>Toggles its output every millisecond.</summary>
    private sealed class SlowToggle : IChip
    {
        private bool _high;

        public void OnPowerOn(IChipContext context) => context.Schedule(1_000_000, 0);

        public void OnInputsChanged(IChipContext context) { }

        public void OnScheduledEvent(IChipContext context, int eventId)
        {
            _high = !_high;
            context.Drive(1, _high ? NetValue.Strong1 : NetValue.Strong0);
            context.Schedule(1_000_000, 0);
        }
    }

    /// <summary>Drives a strong 1 until <c>cutAt</c>, then lets go until <c>backAt</c>, then drives it again.</summary>
    private sealed class Switched(long cutAt, long backAt) : IChip
    {
        public void OnPowerOn(IChipContext context)
        {
            context.Drive(1, NetValue.Strong1);
            context.Schedule(cutAt, 0);
        }

        public void OnInputsChanged(IChipContext context) { }

        public void OnScheduledEvent(IChipContext context, int eventId)
        {
            context.Drive(1, eventId == 0 ? NetValue.Z : NetValue.Strong1);
            if (eventId == 0) context.Schedule(backAt - cutAt, 1);
        }
    }

    /// <summary>A circuit: a chip driving a strong 1 against a module driving a strong 0, on one net. Returns the chip.</summary>
    private static int OnePinAgainstAModule(CircuitBuilder circuit, int board, IChip chip, out int module)
    {
        var part = circuit.AddModule(TestParts.TieDipData, chip);
        module = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong0));
        circuit.Wire(Pin(part, 1), Hole(board, "a7"));
        circuit.Wire(Pin(module, 1), Hole(board, "e7"));
        return part;
    }

    private static double Expected(double seconds) => 4 * (1 - Math.Exp(-seconds * Second / ChipHeat.TimeConstantNanoseconds));

    [Fact]
    public void One_pin_in_permanent_conflict_burns_the_chip_out_after_ten_simulated_seconds_within_one_percent()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var chip = OnePinAgainstAModule(circuit, board, new Tie(NetValue.Strong1), out _);
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());

        engine.Advance((long)(9.9 * Second));
        Assert.False(engine.IsWholeBurnt(chip));
        Assert.True(engine.Heat(chip) is > 0.98 and < 1);

        engine.Advance((long)(0.2 * Second));
        Assert.True(engine.IsWholeBurnt(chip));
        var report = Assert.Single(engine.Reports.ToArray(), r => r.Kind == SimulationReportKind.ChipBurnOut);
        Assert.Equal(chip, report.PartId);
        Assert.InRange(report.Time, 9.9 * Second, 10.1 * Second);
        Assert.Equal(1, engine.Heat(chip));
    }

    [Fact]
    public void The_heat_rises_exponentially_towards_four_times_the_pins_in_conflict()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var chip = OnePinAgainstAModule(circuit, board, new Tie(NetValue.Strong1), out _);
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());

        Assert.Equal(0, engine.Heat(chip));
        engine.Advance(5 * Second);
        Assert.Equal(Expected(5), engine.Heat(chip), 6);
        engine.Advance(3 * Second);
        Assert.Equal(Expected(8), engine.Heat(chip), 6);
    }

    [Fact]
    public void A_module_in_conflict_heats_the_chip_it_fights_and_has_no_heat_itself()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var chip = OnePinAgainstAModule(circuit, board, new Tie(NetValue.Strong1), out var module);
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());

        engine.Advance(20 * Second);

        Assert.True(engine.IsWholeBurnt(chip));
        Assert.False(engine.IsWholeBurnt(module));
        Assert.Equal(0, engine.Heat(module));
    }

    [Fact]
    public void A_part_that_is_not_a_dip_with_outputs_never_heats()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var first = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong1));
        var second = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong0));
        var probe = circuit.AddModule(TestParts.ProbeData, new Tie(NetValue.Z));
        circuit.Wire(Pin(first, 1), Hole(board, "a7"));
        circuit.Wire(Pin(second, 1), Hole(board, "e7"));
        circuit.Wire(Pin(probe, 1), Hole(board, "b7"));
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());

        engine.Advance(30 * Second);

        Assert.Equal([0, 0, 0], new[] { first, second, probe }.Select(engine.Heat));
        Assert.DoesNotContain(engine.Reports.ToArray(), r => r.Kind == SimulationReportKind.ChipBurnOut);
    }

    [Fact]
    public void A_pin_in_conflict_less_than_a_quarter_of_the_time_never_burns_the_chip_out()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var chip = OnePinAgainstAModule(circuit, board, new Pulse(onNs: Pulse.PeriodNs / 5), out _);
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());

        // 400 s, more than eleven time constants: the heat has settled at 4 × 0.2.
        for (var second = 0; second < 400; second++)
        {
            engine.Advance(Second);
            Assert.False(engine.IsWholeBurnt(chip));
        }

        // It would have settled at 4 × 0.2 = 0.8, but the chip is damaged from 25 % on and some of its pulses come out inverted,
        // so no longer fight the module: the Heat stays under that, and the chip never burns.
        Assert.InRange(engine.Heat(chip), 0.5, 0.81);
    }

    [Fact]
    public void A_pin_in_conflict_more_than_a_quarter_of_the_time_burns_the_chip_out()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var chip = OnePinAgainstAModule(circuit, board, new Pulse(onNs: Pulse.PeriodNs * 3 / 10), out _);
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());

        engine.Advance(400 * Second);

        Assert.True(engine.IsWholeBurnt(chip));
    }

    [Fact]
    public void The_heat_falls_back_while_no_pin_is_in_conflict()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var chip = OnePinAgainstAModule(circuit, board, new Switched(cutAt: 5 * Second, backAt: 1000 * Second), out _);
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());

        engine.Advance(5 * Second);
        var peak = engine.Heat(chip);
        engine.Advance(10 * Second);

        Assert.Equal(peak * Math.Exp(-10 * Second / ChipHeat.TimeConstantNanoseconds), engine.Heat(chip), 6);
    }

    /// <summary>Two chips in permanent conflict on one net, in the order of their ids.</summary>
    private static (SimulationEngine Engine, int First, int Second) TwoChips(ulong seed)
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var first = circuit.AddModule(TestParts.TieDipData, new Tie(NetValue.Strong1));
        var second = circuit.AddModule(TestParts.TieDipData, new Tie(NetValue.Strong0));
        circuit.Wire(Pin(first, 1), Hole(board, "a7"));
        circuit.Wire(Pin(second, 1), Hole(board, "e7"));
        var engine = new SimulationEngine(seed);
        engine.Load(circuit.Build());
        return (engine, first, second);
    }

    [Fact]
    public void Two_chips_in_permanent_conflict_burn_one_out_and_the_other_survives_damaged()
    {
        var (engine, first, second) = TwoChips(seed: 1);

        engine.Advance(10 * Second + 1_000_000);

        Assert.Equal(1, new[] { first, second }.Count(engine.IsWholeBurnt));
        var survivor = engine.IsWholeBurnt(first) ? second : first;
        Assert.InRange(engine.Heat(survivor), 0.99, 1);
        Assert.Single(engine.Reports.ToArray(), r => r.Kind == SimulationReportKind.ChipBurnOut);

        // The conflict is over: it cools down, and never burns.
        engine.Advance(100 * Second);
        Assert.False(engine.IsWholeBurnt(survivor));
        Assert.True(engine.Heat(survivor) < 0.1);
    }

    [Fact]
    public void The_same_seed_and_build_burn_the_same_chip_at_the_same_nanosecond_and_the_seed_decides_which()
    {
        (int Which, long At) Run(ulong seed)
        {
            var (engine, first, second) = TwoChips(seed);
            engine.Advance(11 * Second);
            var burn = Assert.Single(engine.Reports.ToArray(), r => r.Kind == SimulationReportKind.ChipBurnOut);
            Assert.Equal(burn.PartId == first ? first : second, burn.PartId);
            return (burn.PartId == first ? 1 : 2, burn.Time);
        }

        Assert.Equal(Run(7), Run(7));
        var chosen = Enumerable.Range(1, 16).Select(seed => Run((ulong)seed).Which).Distinct().Order().ToArray();
        Assert.Equal([1, 2], chosen);
    }

    [Fact]
    public void A_burnt_chip_drives_nothing_hears_nothing_and_heats_no_more()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var supply = circuit.AddModule(TestParts.SupplyData, new Supply());
        var toggle = circuit.AddModule(TestParts.ClockData, new SlowToggle());
        var loud = new Loud(NetValue.Strong1);
        var chip = circuit.AddModule(ChipData, loud);
        var module = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong0));
        circuit.Wire(Pin(supply, 1), Hole(board, "tp1"));
        circuit.Wire(Pin(supply, 2), Hole(board, "tn1"));
        circuit.Wire(Pin(chip, 3), Hole(board, "tn1"));
        circuit.Wire(Pin(chip, 4), Hole(board, "tp1"));
        circuit.Wire(Pin(chip, 1), Hole(board, "a7"));
        circuit.Wire(Pin(module, 1), Hole(board, "e7"));
        circuit.Wire(Pin(toggle, 1), Hole(board, "a30"));
        circuit.Wire(Pin(chip, 2), Hole(board, "b30"));
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());

        engine.Advance(10 * Second + 1_000_000);
        Assert.True(engine.IsWholeBurnt(chip));
        Assert.Equal(NetValue.Strong0, engine.Read(Hole(board, "a7")));
        var heard = (loud.Inputs, loud.Events);

        engine.Advance(2 * Second);

        Assert.Equal(heard, (loud.Inputs, loud.Events));
        Assert.Equal(NetValue.Strong0, engine.Read(Hole(board, "a7")));
        Assert.Equal(1, engine.Heat(chip));
        Assert.Single(engine.Reports.ToArray(), r => r.Kind == SimulationReportKind.ChipBurnOut);
        Assert.False(engine.IsInConflict(chip, 1));
    }

    [Fact]
    public void Cutting_the_power_clears_the_heat_and_it_starts_again_from_zero()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var supply = circuit.AddModule(TestParts.SupplyData, new Supply());
        var vcc = circuit.AddModule(TestParts.TieData, new Switched(cutAt: 5 * Second, backAt: 7 * Second));
        var chip = circuit.AddModule(ChipData, new Loud(NetValue.Strong1));
        var module = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong0));
        circuit.Wire(Pin(supply, 2), Hole(board, "tn1"));
        circuit.Wire(Pin(vcc, 1), Hole(board, "tp1"));
        circuit.Wire(Pin(chip, 3), Hole(board, "tn1"));
        circuit.Wire(Pin(chip, 4), Hole(board, "tp1"));
        circuit.Wire(Pin(chip, 1), Hole(board, "a7"));
        circuit.Wire(Pin(module, 1), Hole(board, "e7"));
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());

        engine.Advance(4 * Second);
        Assert.Equal(Expected(4), engine.Heat(chip), 6);

        engine.Advance(2 * Second);
        Assert.Equal(0, engine.Heat(chip));
        Assert.False(engine.IsWholeBurnt(chip));

        engine.Advance(2 * Second);
        Assert.Equal(Expected(1), engine.Heat(chip), 6);
    }

    [Fact]
    public void The_heat_survives_a_recompilation_while_the_chip_stays_in_place_and_the_burn_keeps_its_instant()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var chip = OnePinAgainstAModule(circuit, board, new Tie(NetValue.Strong1), out _);
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());
        engine.Advance(5 * Second);
        var before = engine.Heat(chip);

        // Another part added: the chip stays where it is.
        circuit.AddModule(TestParts.TieData, new Tie(NetValue.Z));
        engine.Load(circuit.Build());
        Assert.Equal(before, engine.Heat(chip), 9);

        engine.Advance((long)(4.9 * Second));
        Assert.False(engine.IsWholeBurnt(chip));
        engine.Advance((long)(0.2 * Second));
        Assert.True(engine.IsWholeBurnt(chip));
        Assert.InRange(engine.Reports.ToArray().Single(r => r.Kind == SimulationReportKind.ChipBurnOut).Time, 9.9 * Second, 10.1 * Second);
    }

    [Fact]
    public void A_chip_burnt_in_the_circuit_given_is_inert_from_the_start()
    {
        var board = new CircuitPart(1, RetroComputer.Mods.Core.Breadboard.Data, null);
        var burnt = new CircuitPart(2, ChipData, new Loud(NetValue.Strong1), Burnt: true);
        var module = new CircuitPart(3, TestParts.TieData, new Tie(NetValue.Strong0));
        var engine = new SimulationEngine(seed: 1);

        engine.Load(new Circuit([board, burnt, module], [
            new CircuitWire(1, Pin(2, 1), Hole(1, "a7")), new CircuitWire(2, Pin(3, 1), Hole(1, "e7"))]));
        engine.Advance(20 * Second);

        Assert.True(engine.IsWholeBurnt(2));
        Assert.Equal(NetValue.Strong0, engine.Read(Hole(1, "a7")));
        Assert.DoesNotContain(engine.Reports.ToArray(), r => r.Kind == SimulationReportKind.ShortCircuit);
        Assert.Equal(1, engine.Heat(2));
    }

    [Fact]
    public void A_pause_freezes_the_heat_since_the_engine_runs_only_when_advanced()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var chip = OnePinAgainstAModule(circuit, board, new Tie(NetValue.Strong1), out _);
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());
        engine.Advance(3 * Second);
        var frozen = engine.Heat(chip);

        engine.Advance(0);

        Assert.Equal(frozen, engine.Heat(chip));
    }

    [Fact]
    public void The_state_fingerprint_sees_the_heat_and_is_the_same_for_the_same_run()
    {
        ulong Run(long seconds)
        {
            var (engine, _, _) = TwoChips(seed: 3);
            engine.Advance(seconds * Second);
            return engine.StateFingerprint();
        }

        Assert.Equal(Run(4), Run(4));
        Assert.NotEqual(Run(4), Run(5));
    }
}
