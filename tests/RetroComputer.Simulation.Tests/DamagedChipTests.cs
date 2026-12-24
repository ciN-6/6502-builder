using RetroComputer.Modding;
using static RetroComputer.Simulation.Tests.CircuitBuilder;

namespace RetroComputer.Simulation.Tests;

/// <summary>
/// A damaged chip: the step it reached (25 %, 50 %, 75 % of Heat, kept for good) makes some of the levels its outputs
/// take come out inverted, one draw from the seed at each change of the level it asks for, with nothing added to the
/// contract; a healthy chip draws nothing.
/// </summary>
public sealed class DamagedChipTests
{
    private const long Second = 1_000_000_000;
    private const long Period = 1_000;

    /// <summary>Asks for a strong 1 then a strong 0 on OUT, one change each <see cref="Period"/>.</summary>
    private sealed class Toggler : IChip
    {
        private bool _high;

        public void OnPowerOn(IChipContext context) => context.Schedule(Period, 0);

        public void OnInputsChanged(IChipContext context) { }

        public void OnScheduledEvent(IChipContext context, int eventId)
        {
            _high = !_high;
            context.Drive(1, _high ? NetValue.Strong1 : NetValue.Strong0);
            context.Schedule(Period, 0);
        }
    }

    /// <summary>Asks for the same strong 1 at each event, after a first change to it.</summary>
    private sealed class Insistent : IChip
    {
        public void OnPowerOn(IChipContext context) => context.Schedule(Period, 0);

        public void OnInputsChanged(IChipContext context) { }

        public void OnScheduledEvent(IChipContext context, int eventId)
        {
            context.Drive(1, NetValue.Strong1);
            context.Schedule(Period, 0);
        }
    }

    /// <summary>Asks for Z, X, a weak 1 and a weak 0 in turn.</summary>
    private sealed class Mixed : IChip
    {
        private static readonly NetValue[] Cycle = [NetValue.Z, NetValue.X, NetValue.Weak1, NetValue.Weak0];
        private int _next;

        public void OnPowerOn(IChipContext context) => context.Schedule(Period, 0);

        public void OnInputsChanged(IChipContext context) { }

        public void OnScheduledEvent(IChipContext context, int eventId)
        {
            context.Drive(1, Cycle[_next++ % Cycle.Length]);
            context.Schedule(Period, 0);
        }
    }

    /// <summary>Draws from the seeded source at each event, and keeps what it drew.</summary>
    private sealed class Drawer : IChip
    {
        public List<ulong> Drawn { get; } = [];

        public void OnPowerOn(IChipContext context) => context.Schedule(Period, 0);

        public void OnInputsChanged(IChipContext context) { }

        public void OnScheduledEvent(IChipContext context, int eventId)
        {
            Drawn.Add(context.Random.NextUInt64());
            context.Schedule(Period, 0);
        }
    }

    /// <summary>A chip with one output on a board, and the hole its net is read at.</summary>
    private static (SimulationEngine Engine, int Chip, int Board) Alone(IChip chip, int damage, ulong seed = 1)
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var part = circuit.AddModule(TestParts.TieDipData, chip);
        circuit.Wire(Pin(part, 1), Hole(board, "a7"));
        circuit.Damage(part, damage);
        var engine = new SimulationEngine(seed);
        engine.Load(circuit.Build());
        return (engine, part, board);
    }

    /// <summary>How many of <paramref name="changes"/> changes of a toggling chip come out inverted.</summary>
    private static int Inverted(int damage, int changes, ulong seed = 1) => Levels(damage, changes, seed).Count(l => l.Out != l.Asked);

    private static List<(NetValue Asked, NetValue Out)> Levels(int damage, int changes, ulong seed = 1)
    {
        var (engine, _, board) = Alone(new Toggler(), damage, seed);
        var levels = new List<(NetValue, NetValue)>(changes);
        for (var i = 0; i < changes; i++)
        {
            engine.Advance(Period);
            levels.Add((i % 2 == 0 ? NetValue.Strong1 : NetValue.Strong0, engine.Read(Hole(board, "a7"))));
        }
        return levels;
    }

    [Theory]
    [InlineData(1, 1_000)]
    [InlineData(2, 5_000)]
    [InlineData(3, 15_000)]
    public void Each_step_inverts_its_share_of_the_changes_of_level_over_a_large_number_of_them(int step, int expected)
    {
        var inverted = Inverted(step, changes: 100_000);

        // Three standard deviations of a draw at that rate, over a hundred thousand.
        var spread = 3 * Math.Sqrt(100_000.0 * expected / 100_000 * (1 - expected / 100_000.0));
        Assert.InRange(inverted, expected - spread, expected + spread);
    }

    [Fact]
    public void A_healthy_chip_inverts_nothing()
    {
        Assert.Equal(0, Inverted(damage: 0, changes: 20_000));
    }

    [Fact]
    public void An_inverted_level_stays_until_the_chip_asks_for_another_one_and_asking_again_draws_nothing()
    {
        var (engine, chip, board) = Alone(new Insistent(), damage: 3);
        var seen = new HashSet<NetValue>();
        for (var i = 0; i < 2_000; i++)
        {
            engine.Advance(Period);
            if (i > 0) seen.Add(engine.Read(Hole(board, "a7")));
        }
        // One change (Z to a strong 1) and one draw: the level that came out is the same all along.
        Assert.Single(seen);
        Assert.True(engine.HasPart(chip));
    }

    [Fact]
    public void Z_and_X_and_the_weak_levels_asked_for_come_out_as_they_are_or_inverted_but_Z_and_X_never_change()
    {
        var (engine, _, board) = Alone(new Mixed(), damage: 3);
        var read = new List<NetValue>();
        for (var i = 0; i < 4_000; i++)
        {
            engine.Advance(Period);
            read.Add(engine.Read(Hole(board, "a7")));
        }
        for (var i = 0; i < read.Count; i++)
        {
            switch (i % 4)
            {
                case 0: Assert.Equal(NetValue.Z, read[i]); break;
                case 1: Assert.Equal(NetValue.X, read[i]); break;
                case 2: Assert.True(read[i] is NetValue.Weak1 or NetValue.Weak0); break;
                default: Assert.True(read[i] is NetValue.Weak1 or NetValue.Weak0); break;
            }
        }
        Assert.Contains(read.Where((_, i) => i % 4 == 2), v => v == NetValue.Weak0);
    }

    [Fact]
    public void The_same_seed_and_the_same_build_give_the_same_errors_and_another_seed_gives_others()
    {
        var first = Levels(damage: 3, changes: 5_000, seed: 9);
        var again = Levels(damage: 3, changes: 5_000, seed: 9);
        var other = Levels(damage: 3, changes: 5_000, seed: 10);

        Assert.Equal(first, again);
        Assert.NotEqual(first, other);
    }

    [Fact]
    public void A_healthy_chip_draws_nothing_from_the_seed_and_a_damaged_one_does()
    {
        List<ulong> Drawn(int damage, bool withToggler)
        {
            var circuit = new CircuitBuilder();
            var board = circuit.AddBreadboard();
            var drawer = new Drawer();
            circuit.AddModule(TestParts.ClockData, drawer);
            if (withToggler)
            {
                var chip = circuit.AddModule(TestParts.TieDipData, new Toggler());
                circuit.Wire(Pin(chip, 1), Hole(board, "a7"));
                circuit.Damage(chip, damage);
            }
            var engine = new SimulationEngine(seed: 3);
            engine.Load(circuit.Build());
            engine.Advance(1_000 * Period);
            return drawer.Drawn;
        }

        var alone = Drawn(0, withToggler: false);

        Assert.Equal(alone, Drawn(0, withToggler: true));
        Assert.NotEqual(alone, Drawn(3, withToggler: true));
    }

    /// <summary>One pin of a chip held at 1 against a module holding 0: the Heat rises along its gauge.</summary>
    private static (SimulationEngine Engine, int Chip) OnePinInConflict(int seed = 1)
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var chip = circuit.AddModule(TestParts.TieDipData, new Tie(NetValue.Strong1));
        var module = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong0));
        circuit.Wire(Pin(chip, 1), Hole(board, "a7"));
        circuit.Wire(Pin(module, 1), Hole(board, "e7"));
        var engine = new SimulationEngine((ulong)seed);
        engine.Load(circuit.Build());
        return (engine, chip);
    }

    [Fact]
    public void The_chip_goes_up_a_step_at_the_instant_its_Heat_reaches_25_50_and_75_percent_and_tells_it_once_each()
    {
        var (engine, chip) = OnePinInConflict();

        // Heat 4 × (1 − e^(−t ÷ τ)) reaches 25 % at 2.25 s, 50 % at 4.65 s and 75 % at 7.2 s.
        engine.Advance(2 * Second);
        Assert.Equal(0, engine.Damage(chip));
        engine.Advance(Second / 2);
        Assert.Equal(1, engine.Damage(chip));
        engine.Advance(3 * Second);
        Assert.Equal(2, engine.Damage(chip));
        engine.Advance(2 * Second);
        Assert.Equal(3, engine.Damage(chip));
        engine.Advance(3 * Second);
        Assert.True(engine.IsWholeBurnt(chip));

        var steps = engine.Reports.ToArray().Where(r => r.Kind == SimulationReportKind.ChipDamaged).ToArray();
        Assert.Equal([1, 2, 3], steps.Select(r => r.Element));
        Assert.All(steps, r => Assert.Equal(chip, r.PartId));
        Assert.InRange(steps[0].Time, (long)(2.2 * Second), (long)(2.3 * Second));
        Assert.InRange(steps[1].Time, (long)(4.6 * Second), (long)(4.7 * Second));
        Assert.InRange(steps[2].Time, (long)(7.1 * Second), (long)(7.3 * Second));
    }

    [Fact]
    public void A_chip_in_conflict_with_no_change_of_level_still_goes_up_a_step()
    {
        // Tie never drives again after its first call: nothing else tells the engine the Heat moved.
        var (engine, chip) = OnePinInConflict();

        engine.Advance(3 * Second);

        Assert.Equal(1, engine.Damage(chip));
    }

    [Fact]
    public void The_step_stays_when_the_Heat_falls_back_and_when_the_chip_is_a_while_without_conflict()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var chip = circuit.AddModule(TestParts.TieDipData, new Switched(cutAt: 6 * Second));
        var module = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong0));
        circuit.Wire(Pin(chip, 1), Hole(board, "a7"));
        circuit.Wire(Pin(module, 1), Hole(board, "e7"));
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());

        engine.Advance(6 * Second + 1);
        Assert.Equal(2, engine.Damage(chip));

        engine.Advance(300 * Second);
        Assert.True(engine.Heat(chip) < 0.01);
        Assert.Equal(2, engine.Damage(chip));
    }

    /// <summary>Drives a strong 1 until <c>cutAt</c>, then lets go for good.</summary>
    private sealed class Switched(long cutAt) : IChip
    {
        public void OnPowerOn(IChipContext context)
        {
            context.Drive(1, NetValue.Strong1);
            context.Schedule(cutAt, 0);
        }

        public void OnInputsChanged(IChipContext context) { }

        public void OnScheduledEvent(IChipContext context, int eventId) => context.Drive(1, NetValue.Z);
    }

    [Fact]
    public void A_chip_that_reached_a_step_between_two_changes_of_its_pins_keeps_it_when_the_power_is_cut()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var supply = circuit.AddModule(TestParts.SupplyData, new Supply());
        var vcc = circuit.AddModule(TestParts.TieData, new Switched(cutAt: 3 * Second));
        var chip = circuit.AddModule(PoweredChip, new Tie(NetValue.Strong1));
        var module = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong0));
        circuit.Wire(Pin(supply, 2), Hole(board, "tn1"));
        circuit.Wire(Pin(vcc, 1), Hole(board, "tp1"));
        circuit.Wire(Pin(chip, 3), Hole(board, "tn1"));
        circuit.Wire(Pin(chip, 4), Hole(board, "tp1"));
        circuit.Wire(Pin(chip, 1), Hole(board, "a7"));
        circuit.Wire(Pin(module, 1), Hole(board, "e7"));
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());

        engine.Advance(3 * Second - 1);
        Assert.Equal(1, engine.Damage(chip));

        engine.Advance(Second);
        Assert.Equal(0, engine.Heat(chip));
        Assert.Equal(1, engine.Damage(chip));
    }

    private static readonly PartData PoweredChip = new(
        "test.powered-chip", "test.part.powered-chip",
        [new(1, "OUT", PinKind.PushPull), new(2, "IN", PinKind.Input), new(3, "GND", PinKind.Ground), new(4, "VCC", PinKind.Power)],
        new DipPackage(4, DipWidth.Narrow), new Money(1));

    [Fact]
    public void The_step_survives_a_recompilation_while_the_chip_stays_in_place()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var chip = circuit.AddModule(TestParts.TieDipData, new Tie(NetValue.Strong1));
        var module = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong0));
        circuit.Wire(Pin(chip, 1), Hole(board, "a7"));
        var wire = circuit.Wire(Pin(module, 1), Hole(board, "e7"));
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());
        engine.Advance(5 * Second);
        Assert.Equal(2, engine.Damage(chip));

        circuit.RemoveWire(wire);
        engine.Load(circuit.Build());
        engine.Advance(200 * Second);

        Assert.Equal(2, engine.Damage(chip));
    }

    [Fact]
    public void A_chip_given_with_a_step_has_it_from_the_start_and_tells_nothing()
    {
        var (engine, chip, board) = Alone(new Toggler(), damage: 2);

        Assert.Equal(2, engine.Damage(chip));
        engine.Advance(10 * Period);
        Assert.DoesNotContain(engine.Reports.ToArray(), r => r.Kind == SimulationReportKind.ChipDamaged);
        Assert.Equal(2, engine.Damage(chip));
        Assert.True(engine.HasPart(chip) && board > 0);
    }

    [Fact]
    public void A_chip_that_stays_in_place_takes_the_step_the_build_gives_it_when_higher()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var chip = circuit.AddModule(TestParts.TieDipData, new Tie(NetValue.Strong1));
        circuit.Wire(Pin(chip, 1), Hole(board, "a7"));
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());

        circuit.Damage(chip, 3);
        engine.Load(circuit.Build());

        Assert.Equal(3, engine.Damage(chip));
        circuit.Damage(chip, 1);
        engine.Load(circuit.Build());
        Assert.Equal(3, engine.Damage(chip));
    }

    [Fact]
    public void The_survivor_of_two_chips_in_conflict_to_the_death_keeps_the_third_step()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var first = circuit.AddModule(TestParts.TieDipData, new Tie(NetValue.Strong1));
        var second = circuit.AddModule(TestParts.TieDipData, new Tie(NetValue.Strong0));
        circuit.Wire(Pin(first, 1), Hole(board, "a7"));
        circuit.Wire(Pin(second, 1), Hole(board, "e7"));
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());

        engine.Advance(10 * Second + 1_000_000);
        var survivor = engine.IsWholeBurnt(first) ? second : first;
        engine.Advance(200 * Second);

        Assert.False(engine.IsWholeBurnt(survivor));
        Assert.Equal(3, engine.Damage(survivor));
    }

    [Fact]
    public void A_part_that_does_not_heat_has_no_step_and_the_state_fingerprint_sees_the_step()
    {
        ulong Fingerprint(int damage)
        {
            var (engine, _, _) = Alone(new Toggler(), damage);
            engine.Advance(10 * Period);
            return engine.StateFingerprint();
        }

        var circuit = new CircuitBuilder();
        var module = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong1));
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());
        engine.Advance(Second);

        Assert.Equal(0, engine.Damage(module));
        Assert.Equal(Fingerprint(1), Fingerprint(1));
        Assert.NotEqual(Fingerprint(0), Fingerprint(1));
    }
}
