using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// The supplies of the core mod (the powered breadboard and the power module) burning out from a short, through the rules layer
/// with the logic stepped by hand, on simulated time only: the same rule for both, 0.5 simulated seconds, announced by the
/// supply's name and the cause.
/// </summary>
public sealed class SupplyShortCircuitTests
{
    private const int Board = 1, Other = 2, Module = 4;
    private const long Second = 1_000_000_000;

    private static (LogicLoop Loop, LcdTechBench.HandClock Clock, List<GameEvent> Events) Start(int boards, params string[] more)
    {
        var career = new Career();
        career.Inventory.Add("core.breadboard", "powered", boards);
        career.Inventory.Add("core.wire", 10);
        foreach (var part in more)
            career.Inventory.Add(part);
        var clock = new LcdTechBench.HandClock();
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, clock, () => 42, CoreMod.Loaded.Techs);
        loop.Send(new PlacePart(1, Board, "core.breadboard", "powered", default));
        return (loop, clock, []);
    }

    private static void Wire(LogicLoop loop, int id, CircuitPoint from, CircuitPoint to) =>
        loop.Send(new AddWire(100 + id, id, "core.wire", null, from, to));

    private static CircuitPoint Hole(int board, string hole) => CircuitPoint.AtHole(board, hole);

    /// <summary>Switches the power on and runs until the simulated time reaches <paramref name="time"/>, taking the events told.</summary>
    private static Snapshot RunTo(LogicLoop loop, LcdTechBench.HandClock clock, List<GameEvent> events, long time)
    {
        Snapshot snapshot;
        do
        {
            snapshot = LcdTechBench.Slice(loop, clock);
            while (loop.TryTakeEvent(out var gameEvent))
                events.Add(gameEvent);
        }
        while (snapshot.SimulatedTime < time);
        return snapshot;
    }

    private static bool IsBurnt(Snapshot snapshot, int placedId) => snapshot.Topology.Parts.Single(part => part.Part.Id == placedId).IsBurnt;

    [Fact]
    public void A_plus_rail_joined_to_a_minus_rail_burns_the_powered_breadboard_out_after_half_a_second_and_announces_its_supply()
    {
        var (loop, clock, events) = Start(1);
        Wire(loop, 10, Hole(Board, "tp1"), Hole(Board, "bn1"));
        loop.Send(new SetPower(2, On: true));

        var before = RunTo(loop, clock, events, Second / 4);
        Assert.False(IsBurnt(before, Board));
        var after = RunTo(loop, clock, events, Second);

        Assert.Empty(events.OfType<Rejected>());
        var burnt = Assert.Single(events.OfType<PartBurntOut>());
        Assert.Equal((Board, "core.breadboard", BurnOutCause.SupplyShortCircuit), (burnt.PlacedId, burnt.PartId, burnt.Cause));
        Assert.Equal("core.supply.powered-breadboard", burnt.ElementNameKey);
        Assert.InRange(burnt.Time, 0.495 * Second, 0.505 * Second);
        Assert.True(IsBurnt(after, Board));
        Assert.True(after.IsPowered);
        Assert.Equal(NetValue.Z, after.NetValues[after.Topology.NetOf(Hole(Board, "tp9"))]);
    }

    [Fact]
    public void A_power_module_and_a_powered_breadboard_joined_the_wrong_way_burn_out_together_and_the_modules_led_goes_out()
    {
        var (loop, clock, events) = Start(1, "core.power-module");
        loop.Send(new PlacePart(3, Module, "core.power-module", null, new WorkbenchPoint(-300, 0)));
        Wire(loop, 20, CircuitPoint.AtPin(Module, 1), Hole(Board, "tn1"));
        Wire(loop, 21, CircuitPoint.AtPin(Module, 2), Hole(Board, "tp1"));
        loop.Send(new SetPower(2, On: true));

        var lit = RunTo(loop, clock, events, Second / 4);
        var powerLed = lit.Topology.Parts.Single(part => part.Part.Id == Module).VisualOffset;
        Assert.True(lit.PartVisuals[powerLed] > 0.99);
        var after = RunTo(loop, clock, events, 2 * Second);

        Assert.Equal([Board, Module], events.OfType<PartBurntOut>().Select(burnt => burnt.PlacedId).Order());
        Assert.All(events.OfType<PartBurntOut>(), burnt => Assert.Equal(BurnOutCause.SupplyShortCircuit, burnt.Cause));
        Assert.Contains(events.OfType<PartBurntOut>(), burnt => burnt.ElementNameKey == "core.supply.power-module");
        Assert.True(IsBurnt(after, Board) && IsBurnt(after, Module));
        Assert.Equal(0, after.PartVisuals[powerLed]);
    }

    [Fact]
    public void Joined_the_right_way_a_power_module_and_two_powered_breadboards_burn_nothing()
    {
        var (loop, clock, events) = Start(2, "core.power-module");
        loop.Send(new PlacePart(3, Other, "core.breadboard", "powered", new WorkbenchPoint(0, 3000)));
        loop.Send(new PlacePart(5, Module, "core.power-module", null, new WorkbenchPoint(-300, 0)));
        Wire(loop, 20, CircuitPoint.AtPin(Module, 1), Hole(Board, "tp1"));
        Wire(loop, 21, CircuitPoint.AtPin(Module, 2), Hole(Board, "tn1"));
        Wire(loop, 22, Hole(Board, "bp1"), Hole(Other, "tp1"));
        Wire(loop, 23, Hole(Board, "bn1"), Hole(Other, "tn1"));
        loop.Send(new SetPower(2, On: true));

        var after = RunTo(loop, clock, events, 3 * Second);

        Assert.Empty(events.OfType<Rejected>());
        Assert.Empty(events.OfType<PartBurntOut>());
        Assert.Empty(events.OfType<ShortCircuit>());
        Assert.False(IsBurnt(after, Board) || IsBurnt(after, Other) || IsBurnt(after, Module));
    }

    [Fact]
    public void The_same_seed_and_build_burn_at_the_same_instant_to_the_nanosecond()
    {
        long Instant()
        {
            var (loop, clock, events) = Start(1);
            Wire(loop, 10, Hole(Board, "tp1"), Hole(Board, "bn1"));
            loop.Send(new SetPower(2, On: true));
            RunTo(loop, clock, events, Second);
            return events.OfType<PartBurntOut>().Single().Time;
        }

        Assert.Equal(500_000_000, Instant());
        Assert.Equal(Instant(), Instant());
    }
}
