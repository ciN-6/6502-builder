using RetroComputer.Modding;
using static RetroComputer.Simulation.Tests.CircuitBuilder;

namespace RetroComputer.Simulation.Tests;

/// <summary>
/// The engine knows which pins of which parts are in conflict, from the start of the conflict to its end, on both sides:
/// every pin driving strongly a net whose strong drivers disagree, through the contacts made included.
/// </summary>
public sealed class PinConflictTests
{
    /// <summary>Legs 1 and 4 joined, and 2 and 3; legs 1 and 2 joined while pressed.</summary>
    private static readonly PartData ButtonData = new(
        "test.button", "test.part.button",
        [new(1, "1", PinKind.Passive), new(2, "2", PinKind.Passive), new(3, "3", PinKind.Passive), new(4, "4", PinKind.Passive)],
        new DipPackage(4, DipWidth.Narrow), new Money(1),
        controls: [new ControlData("press", "test.control.press", ControlKind.PushButton)],
        contacts: [new ContactData([1, 4]), new ContactData([2, 3]), new ContactData([1, 2], "press")]);

    private static readonly GradeData Powered = new("powered", "test.grade.powered", new Money(2))
    {
        Holes = [new("pos1", 0, 500), new("pos2", 100, 500), new("neg1", 0, 600), new("neg2", 100, 600)],
        HoleGroups = [new(["pos1", "pos2"]) { Level = HoleLevel.FiveVolts }, new(["neg1", "neg2"]) { Level = HoleLevel.Ground }],
    };

    private static readonly PartData PoweredBoardData = new(
        "test.board", "test.part.board", [], new BoardPackage(), new Money(1),
        grades: [Powered], holes: [new("a1", 0, 0)], holeGroups: [new(["a1"])]);

    /// <summary>Drives nothing until 500 ns, then a strong 1 for 1 000 ns, then nothing again: a conflict a frame never sees.</summary>
    private sealed class Pulse : IChip
    {
        public void OnPowerOn(IChipContext context) => context.Schedule(500, 0);

        public void OnInputsChanged(IChipContext context) { }

        public void OnScheduledEvent(IChipContext context, int eventId)
        {
            context.Drive(1, eventId == 0 ? NetValue.Strong1 : NetValue.Z);
            if (eventId == 0) context.Schedule(1_000, 1);
        }
    }

    private static bool[] Take(SimulationEngine engine, int part, int pins = 1)
    {
        var taken = new bool[pins];
        engine.TakePinConflicts(part, taken);
        return taken;
    }

    [Fact]
    public void Both_pins_of_two_opposed_outputs_are_in_conflict_from_the_start()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var high = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong1));
        var low = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong0));
        var apart = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong1));
        circuit.Wire(Pin(high, 1), Hole(board, "a7"));
        circuit.Wire(Pin(low, 1), Hole(board, "e7"));
        circuit.Wire(Pin(apart, 1), Hole(board, "a20"));
        var engine = new SimulationEngine(seed: 1);

        engine.Load(circuit.Build());

        Assert.True(engine.IsInConflict(high, 1));
        Assert.True(engine.IsInConflict(low, 1));
        Assert.False(engine.IsInConflict(apart, 1));
    }

    [Fact]
    public void Two_outputs_driving_the_same_level_are_no_conflict()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var first = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong1));
        var second = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong1));
        circuit.Wire(Pin(first, 1), Hole(board, "a7"));
        circuit.Wire(Pin(second, 1), Hole(board, "e7"));
        var engine = new SimulationEngine(seed: 1);

        engine.Load(circuit.Build());

        Assert.False(engine.IsInConflict(first, 1));
        Assert.False(engine.IsInConflict(second, 1));
        Assert.False(Take(engine, first)[0]);
    }

    [Fact]
    public void Every_strong_driver_of_the_net_is_in_conflict_but_a_weak_one_is_not()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var high = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong1));
        var sameLevel = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong1));
        var low = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong0));
        var weak = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Weak0));
        circuit.Wire(Pin(high, 1), Hole(board, "a7"));
        circuit.Wire(Pin(sameLevel, 1), Hole(board, "b7"));
        circuit.Wire(Pin(low, 1), Hole(board, "c7"));
        circuit.Wire(Pin(weak, 1), Hole(board, "d7"));
        var engine = new SimulationEngine(seed: 1);

        engine.Load(circuit.Build());

        Assert.Equal([true, true, true, false], new[] { high, sameLevel, low, weak }.Select(part => engine.IsInConflict(part, 1)));
    }

    [Fact]
    public void A_pin_stops_being_in_conflict_when_the_conflict_ends_and_the_time_in_conflict_adds_up()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var clock = circuit.AddModule(TestParts.ClockData, new Clock());
        var low = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong0));
        circuit.Wire(Pin(clock, 1), Hole(board, "a7"));
        circuit.Wire(Pin(low, 1), Hole(board, "e7"));
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());

        engine.Advance(Clock.HalfPeriodNs);
        Assert.True(engine.IsInConflict(clock, 1));
        Assert.True(engine.IsInConflict(low, 1));
        Assert.Equal(0, engine.ConflictNanoseconds(clock, 1));

        engine.Advance(Clock.HalfPeriodNs / 2);
        Assert.Equal(Clock.HalfPeriodNs / 2, engine.ConflictNanoseconds(low, 1));

        engine.Advance(Clock.HalfPeriodNs / 2);
        Assert.False(engine.IsInConflict(clock, 1));
        Assert.False(engine.IsInConflict(low, 1));
        Assert.Equal(Clock.HalfPeriodNs, engine.ConflictNanoseconds(clock, 1));

        engine.Advance(2 * Clock.HalfPeriodNs);
        Assert.Equal(2 * Clock.HalfPeriodNs, engine.ConflictNanoseconds(clock, 1));
    }

    [Fact]
    public void A_conflict_that_started_and_ended_between_two_takes_is_still_told_once()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var pulse = circuit.AddModule(TestParts.TieData, new Pulse());
        var low = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong0));
        circuit.Wire(Pin(pulse, 1), Hole(board, "a7"));
        circuit.Wire(Pin(low, 1), Hole(board, "e7"));
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());
        Assert.False(Take(engine, pulse)[0]);

        engine.Advance(4_000_000);

        Assert.False(engine.IsInConflict(pulse, 1));
        Assert.Equal(1_000, engine.ConflictNanoseconds(pulse, 1));
        Assert.True(Take(engine, pulse)[0]);
        Assert.True(Take(engine, low)[0]);
        Assert.False(Take(engine, pulse)[0]);
        Assert.False(Take(engine, low)[0]);
    }

    [Fact]
    public void A_conflict_still_going_is_told_at_each_take()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var high = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong1));
        var low = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong0));
        circuit.Wire(Pin(high, 1), Hole(board, "a7"));
        circuit.Wire(Pin(low, 1), Hole(board, "e7"));
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());

        Assert.True(Take(engine, high)[0]);
        engine.Advance(1_000);
        Assert.True(Take(engine, high)[0]);
    }

    [Fact]
    public void A_pressed_button_puts_the_pins_on_both_sides_in_conflict_and_released_it_ends_it()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var button = circuit.AddDip(ButtonData, null, board, 20);
        var high = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong1));
        var low = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong0));
        circuit.Wire(Pin(high, 1), Hole(board, "a20"));
        circuit.Wire(Pin(low, 1), Hole(board, "a21"));
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());
        Assert.False(engine.IsInConflict(high, 1));

        engine.SetControl(button, 0, 1);
        Assert.True(engine.IsInConflict(high, 1));
        Assert.True(engine.IsInConflict(low, 1));

        engine.SetControl(button, 0, 0);
        Assert.False(engine.IsInConflict(high, 1));
        Assert.False(engine.IsInConflict(low, 1));
    }

    [Fact]
    public void An_output_against_a_rail_of_the_other_level_is_in_conflict_like_any_other()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBoard(PoweredBoardData, Powered);
        var low = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong0));
        var opposed = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong1));
        circuit.Wire(Pin(low, 1), Hole(board, "pos2"));
        circuit.Wire(Pin(opposed, 1), Hole(board, "neg1"));
        var engine = new SimulationEngine(seed: 1);

        engine.Load(circuit.Build());

        Assert.True(engine.IsInConflict(low, 1));
        Assert.True(engine.IsInConflict(opposed, 1));
    }

    [Fact]
    public void A_conflict_that_lasts_through_a_recompilation_goes_on_and_one_that_the_edit_ends_ends()
    {
        var circuit = new CircuitBuilder();
        var board = circuit.AddBreadboard();
        var high = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong1));
        var low = circuit.AddModule(TestParts.TieData, new Tie(NetValue.Strong0));
        circuit.Wire(Pin(high, 1), Hole(board, "a7"));
        circuit.Wire(Pin(low, 1), Hole(board, "e7"));
        var engine = new SimulationEngine(seed: 1);
        engine.Load(circuit.Build());

        circuit.Wire(Hole(board, "b7"), Hole(board, "a20"));
        engine.Load(circuit.Build());
        Assert.True(engine.IsInConflict(high, 1));
        Assert.True(engine.IsInConflict(low, 1));

        var apart = new CircuitBuilder();
        var other = apart.AddBreadboard();
        var alone = apart.AddModule(TestParts.TieData, new Tie(NetValue.Strong1));
        apart.Wire(Pin(alone, 1), Hole(other, "a7"));
        engine.Load(apart.Build());
        Assert.False(engine.IsInConflict(high, 1));
        Assert.False(engine.IsInConflict(low, 1));
    }

    [Fact]
    public void Asking_about_a_part_that_is_not_there_says_no()
    {
        var engine = new SimulationEngine(seed: 1);

        Assert.False(engine.IsInConflict(99, 1));
        Assert.Equal(0, engine.ConflictNanoseconds(99, 1));
        Assert.False(engine.TakePinConflicts(99, new bool[1]));
    }
}
