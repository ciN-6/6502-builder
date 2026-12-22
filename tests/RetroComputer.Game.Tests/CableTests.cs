using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Simulation;
using static RetroComputer.Game.Tests.LoopDriver;

namespace RetroComputer.Game.Tests;

/// <summary>
/// A cable is a wire with several conductors (ADR-0012): each end a straight row of plugs one pin pitch apart on one holder,
/// conductor <c>i</c> joining plug <c>i</c> to plug <c>i</c> in a net of its own.
/// </summary>
public sealed class CableTests
{
    private const int CableId = 10;
    private const int Source = 2;
    private const int SecondBoard = 3;

    private static readonly IReadOnlyList<CircuitPoint> Column = [Hole("a1"), Hole("b1"), Hole("c1")];

    /// <summary>The board, a part driving its first pin high and a second board, each placed apart.</summary>
    private static LoopDriver Driver()
    {
        var driver = new LoopDriver();
        driver.Career.Inventory.Add(TestParts.Cable.Id, 3);
        driver.Career.Inventory.Add(TestParts.Board.Id, 1);
        driver.Send(id => new PlacePart(id, Board, TestParts.Board.Id, null, default));
        driver.Send(id => new PlacePart(id, Source, TestParts.Noise.Id, null, new WorkbenchPoint(2000, 0)));
        driver.Send(id => new PlacePart(id, SecondBoard, TestParts.Board.Id, null, new WorkbenchPoint(0, 1000)));
        driver.Slice();
        return driver;
    }

    private static IReadOnlyList<CircuitPoint> Pins(int part, params int[] pins) => [.. pins.Select(pin => CircuitPoint.AtPin(part, pin))];

    private static Func<long, Command> Draw(WireEnd from, WireEnd to, int placedId = CableId, IReadOnlyList<WorkbenchPoint>? bends = null) =>
        id => new AddWire(id, placedId, TestParts.Cable.Id, null, from, to, bends);

    /// <summary>Plugs on the first three pins of the module, which run along x from its origin; plug 1 at the left.</summary>
    private static WireEnd Header() => new(Pins(Source, 1, 2, 3));

    private static string RejectedKey(LoopDriver driver)
    {
        driver.Slice();
        return Assert.IsType<Rejected>(Assert.Single(driver.Events())).MessageKey;
    }

    [Fact]
    public void A_cable_drawn_from_a_column_of_holes_to_pins_joins_plug_i_to_plug_i_in_a_net_of_its_own()
    {
        var driver = Driver();

        driver.Send(Draw(new WireEnd(Column, Orientation.Quarter), Header()));
        var drawn = driver.Slice();

        Assert.Empty(driver.Events());
        var cable = Assert.Single(drawn.Topology.Wires);
        Assert.Equal(3, cable.Wire.Conductors);
        Assert.Equal(Orientation.Quarter, cable.Wire.From.Orientation);
        Assert.Equal(3, cable.Nets.Length);
        Assert.Equal(3, cable.Nets.Distinct().Count());
        Assert.All(cable.Nets, net => Assert.True(net >= 0));
        Assert.Equal(drawn.Topology.NetOf(Column[1]), drawn.Topology.NetOf(CircuitPoint.AtPin(Source, 2)));
        Assert.NotEqual(drawn.Topology.NetOf(Column[0]), drawn.Topology.NetOf(CircuitPoint.AtPin(Source, 2)));
    }

    [Fact]
    public void Turning_one_end_flips_the_cable_and_conductor_i_still_joins_plug_i()
    {
        var driver = Driver();
        // The module's row read the other way: plug 1 on pin 3, the end turned half a turn.
        var flipped = new WireEnd(Pins(Source, 3, 2, 1), Orientation.Half);
        // Moved to the right of plug 1 the row runs left, so plug 1 is at pin 3's place and plug 3 at pin 1's.

        driver.Send(Draw(new WireEnd(Column, Orientation.Quarter), flipped));
        var drawn = driver.Slice();

        Assert.Empty(driver.Events());
        Assert.Equal(drawn.Topology.NetOf(Column[0]), drawn.Topology.NetOf(CircuitPoint.AtPin(Source, 3)));
        Assert.Equal(drawn.Topology.NetOf(Column[2]), drawn.Topology.NetOf(CircuitPoint.AtPin(Source, 1)));
    }

    [Fact]
    public void A_row_that_runs_the_wrong_way_for_its_Orientation_is_refused()
    {
        var driver = Driver();

        driver.Send(Draw(new WireEnd(Column, Orientation.None), Header()));

        Assert.Equal(RejectionKeys.CableEndNotARow, RejectedKey(driver));
        Assert.Empty(driver.Slice().Topology.Wires);
    }

    [Fact]
    public void A_row_with_a_gap_is_refused()
    {
        var driver = Driver();

        driver.Send(Draw(new WireEnd([Hole("a1"), Hole("b1"), Hole("c1")], Orientation.Quarter), new WireEnd(Pins(Source, 1, 2, 4))));

        Assert.Equal(RejectionKeys.CableEndNotARow, RejectedKey(driver));
    }

    [Fact]
    public void An_end_on_holes_and_pins_together_is_refused()
    {
        var driver = Driver();
        var mixed = new WireEnd([Hole("a1"), Hole("a2"), CircuitPoint.AtPin(Source, 5)]);

        driver.Send(Draw(mixed, Header()));

        Assert.Equal(RejectionKeys.CableEndMixed, RejectedKey(driver));
        Assert.Empty(driver.Slice().Topology.Wires);
    }

    [Fact]
    public void An_end_straddling_two_parts_is_refused()
    {
        var driver = Driver();
        var straddling = new WireEnd([Hole("a1"), Hole("a2"), CircuitPoint.AtHole(SecondBoard, "a3")]);

        driver.Send(Draw(straddling, Header()));

        Assert.Equal(RejectionKeys.CableEndStraddles, RejectedKey(driver));
        Assert.Empty(driver.Slice().Topology.Wires);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void An_end_with_a_number_of_plugs_other_than_the_conductors_is_refused(int plugs)
    {
        var driver = Driver();
        var wrong = new WireEnd(Pins(Source, [.. Enumerable.Range(1, plugs)]));

        driver.Send(Draw(wrong, wrong));

        Assert.Equal(RejectionKeys.CableWrongPlugCount, RejectedKey(driver));
    }

    [Fact]
    public void A_row_along_one_strip_is_allowed_and_shorts_its_conductors()
    {
        var driver = Driver();
        var along = new WireEnd([Hole("a1"), Hole("a2"), Hole("a3")]);

        driver.Send(Draw(along, Header()));
        var drawn = driver.Slice();

        Assert.Empty(driver.Events());
        Assert.Single(Assert.Single(drawn.Topology.Wires).Nets.Distinct());
        Assert.Equal(drawn.Topology.NetOf(CircuitPoint.AtPin(Source, 1)), drawn.Topology.NetOf(CircuitPoint.AtPin(Source, 3)));
    }

    [Fact]
    public void Every_plug_in_a_hole_takes_the_hole_like_the_end_of_a_wire_and_the_holes_are_free_again_when_it_is_removed()
    {
        var driver = Driver();
        driver.Send(Draw(new WireEnd(Column, Orientation.Quarter), Header()));
        driver.Slice();
        var build = driver.Career.MainWorkbench.Build;

        Assert.All(Column, plug => Assert.Equal(CableId, build.Occupant(Board, plug.Hole!)));
        driver.Send(id => new AddWire(id, 11, TestParts.Wire.Id, null, Hole("b1"), Hole("b4")));
        Assert.Equal(RejectionKeys.HoleOccupied, RejectedKey(driver));

        driver.Send(id => new RemoveWire(id, CableId));
        driver.Slice();

        Assert.All(Column, plug => Assert.True(build.IsFree(Board, plug.Hole!)));
        Assert.Equal(3, driver.Career.Inventory.Count(TestParts.Cable.Id, null));
    }

    [Fact]
    public void A_plug_on_a_pin_does_not_stop_another_wire_on_the_same_pin()
    {
        var driver = Driver();
        driver.Send(Draw(new WireEnd(Column, Orientation.Quarter), Header()));
        driver.Send(id => new AddWire(id, 11, TestParts.Wire.Id, null, CircuitPoint.AtPin(Source, 1), Hole("a4")));
        driver.Slice();

        Assert.Empty(driver.Events());
    }

    [Fact]
    public void Drawing_bending_and_removing_a_cable_are_each_one_undo_step()
    {
        var driver = Driver();
        driver.Send(Draw(new WireEnd(Column, Orientation.Quarter), Header()));
        driver.Send(id => new BendWire(id, CableId, [new WorkbenchPoint(500, 500)]));
        driver.Slice();
        driver.Send(id => new RemoveWire(id, CableId));
        driver.Slice();

        driver.Send(id => new Undo(id));
        var restored = driver.Slice();
        Assert.Equal([new WorkbenchPoint(500, 500)], Assert.Single(restored.Topology.Wires).Wire.Bends);

        driver.Send(id => new Undo(id));
        var unbent = driver.Slice();
        Assert.Empty(Assert.Single(unbent.Topology.Wires).Wire.Bends);

        driver.Send(id => new Undo(id));
        var undrawn = driver.Slice();
        Assert.Empty(undrawn.Topology.Wires);
        Assert.Equal(3, driver.Career.Inventory.Count(TestParts.Cable.Id, null));
        Assert.All(Column, plug => Assert.True(driver.Career.MainWorkbench.Build.IsFree(Board, plug.Hole!)));

        driver.Send(id => new Redo(id));
        var redrawn = Assert.Single(driver.Slice().Topology.Wires).Wire;
        Assert.Equal(new WireEnd(Column, Orientation.Quarter), redrawn.From);
    }

    [Fact]
    public void An_end_on_pins_follows_its_part_and_turns_with_it()
    {
        var driver = Driver();
        driver.Send(Draw(new WireEnd(Column, Orientation.Quarter), Header(), bends: [new WorkbenchPoint(500, 500)]));
        driver.Slice();

        driver.Send(id => new MovePart(id, Source, new WorkbenchPoint(3000, 500), null, Orientation.Quarter));
        var moved = driver.Slice();

        Assert.Empty(driver.Events());
        var cable = Assert.Single(moved.Topology.Wires).Wire;
        Assert.Equal(Pins(Source, 1, 2, 3), cable.To.Plugs);
        Assert.Equal(Orientation.Quarter, cable.To.Orientation);
        Assert.Equal(moved.Topology.NetOf(Column[0]), moved.Topology.NetOf(CircuitPoint.AtPin(Source, 1)));
        // One undo takes back the move and the turn of the end together.
        driver.Send(id => new Undo(id));
        Assert.Equal(Orientation.None, Assert.Single(driver.Slice().Topology.Wires).Wire.To.Orientation);
    }

    [Fact]
    public void A_conductor_from_a_plug_to_the_same_plug_is_refused()
    {
        var driver = Driver();

        driver.Send(Draw(Header(), Header()));

        Assert.Equal(RejectionKeys.WireEndsTogether, RejectedKey(driver));
    }

    [Fact]
    public void A_wire_of_one_conductor_takes_ends_of_one_plug_with_no_row_to_check()
    {
        var driver = Driver();

        driver.Send(id => new AddWire(id, 11, TestParts.Wire.Id, null, Hole("a1"), CircuitPoint.AtPin(Source, 5)));
        var drawn = driver.Slice();

        Assert.Empty(driver.Events());
        var wire = Assert.Single(drawn.Topology.Wires);
        Assert.Equal(1, wire.Wire.Conductors);
        Assert.Equal(wire.Net, Assert.Single(wire.Nets));
    }

    private static readonly WireEnd Row = new([Hole("a1"), Hole("a2"), Hole("a3")]);
    private static readonly WireEnd Shifted = new([Hole("a2"), Hole("a3"), Hole("a4")]);

    /// <summary>A cable from holes <c>a1</c>–<c>a3</c> to the module's header, bent once.</summary>
    private static LoopDriver DrawnAlongA()
    {
        var driver = Driver();
        driver.Send(Draw(Row, Header(), bends: [new WorkbenchPoint(500, 500)]));
        driver.Slice();
        return driver;
    }

    private static Func<long, Command> MoveEnd(WireEndSide side, WireEnd end, int placedId = CableId) =>
        id => new MoveWireEnd(id, placedId, side, end);

    [Fact]
    public void Moving_an_end_keeps_the_other_end_the_Bends_the_grade_and_the_inventory_and_frees_the_holes_left()
    {
        var driver = DrawnAlongA();
        var column = new WireEnd([Hole("a4"), Hole("b4")], Orientation.Quarter);
        var target = new WireEnd([Hole("b2"), Hole("b3"), Hole("b4")]);

        driver.Send(MoveEnd(WireEndSide.From, target));
        var moved = driver.Slice();

        Assert.Empty(driver.Events());
        var cable = Assert.Single(moved.Topology.Wires).Wire;
        Assert.Equal((CableId, target, Header()), (cable.Id, cable.From, cable.To));
        Assert.Equal("standard", cable.Grade);
        Assert.Equal([new WorkbenchPoint(500, 500)], cable.Bends);
        Assert.Equal(2, driver.Career.Inventory.Count(TestParts.Cable.Id, null));
        var build = driver.Career.MainWorkbench.Build;
        Assert.All(Row.Plugs, plug => Assert.True(build.IsFree(Board, plug.Hole!)));
        Assert.All(target.Plugs, plug => Assert.Equal(CableId, build.Occupant(Board, plug.Hole!)));
        Assert.True(build.IsFree(Board, column.First.Hole!));
    }

    [Fact]
    public void The_other_end_can_be_moved_too_onto_pins()
    {
        var driver = DrawnAlongA();
        var target = new WireEnd(Pins(Source, 4, 5, 6));

        driver.Send(MoveEnd(WireEndSide.To, target));
        var moved = driver.Slice();

        Assert.Empty(driver.Events());
        var cable = Assert.Single(moved.Topology.Wires).Wire;
        Assert.Equal((Row, target), (cable.From, cable.To));
    }

    [Fact]
    public void An_end_shifts_by_one_hole_onto_holes_it_is_itself_in()
    {
        var driver = DrawnAlongA();

        driver.Send(MoveEnd(WireEndSide.From, Shifted));
        var moved = driver.Slice();

        Assert.Empty(driver.Events());
        Assert.Equal(Shifted, Assert.Single(moved.Topology.Wires).Wire.From);
        var build = driver.Career.MainWorkbench.Build;
        Assert.True(build.IsFree(Board, "a1"));
        Assert.Equal(CableId, build.Occupant(Board, "a4"));
    }

    [Fact]
    public void A_moved_end_changes_the_nets()
    {
        var driver = DrawnAlongA();

        driver.Send(MoveEnd(WireEndSide.From, new WireEnd(Column, Orientation.Quarter)));
        var moved = driver.Slice();

        Assert.Equal(moved.Topology.NetOf(Hole("b1")), moved.Topology.NetOf(CircuitPoint.AtPin(Source, 2)));
        Assert.NotEqual(moved.Topology.NetOf(Hole("a1")), moved.Topology.NetOf(CircuitPoint.AtPin(Source, 2)));
    }

    [Theory]
    [InlineData("b1")]
    [InlineData("b4")]
    public void An_end_moved_onto_a_taken_hole_is_refused_and_nothing_changes(string taken)
    {
        var driver = DrawnAlongA();
        driver.Send(id => new AddWire(id, 11, TestParts.Wire.Id, null, Hole(taken), Hole("c1")));
        driver.Slice();

        driver.Send(MoveEnd(WireEndSide.From, taken == "b1" ? new WireEnd([Hole("b1"), Hole("b2"), Hole("b3")]) : new WireEnd([Hole("b2"), Hole("b3"), Hole("b4")])));

        Assert.Equal(RejectionKeys.HoleOccupied, RejectedKey(driver));
        AssertUnmoved(driver);
    }

    [Fact]
    public void An_end_moved_onto_the_other_end_of_the_same_cable_is_refused()
    {
        var driver = Driver();
        driver.Send(Draw(Row, new WireEnd([Hole("b1"), Hole("b2"), Hole("b3")])));
        driver.Slice();

        driver.Send(MoveEnd(WireEndSide.From, new WireEnd([Hole("b2"), Hole("b3"), Hole("b4")])));

        Assert.Equal(RejectionKeys.HoleOccupied, RejectedKey(driver));
        Assert.Equal(Row, Assert.Single(driver.Slice().Topology.Wires).Wire.From);
    }

    [Fact]
    public void An_end_moved_with_a_wrong_number_of_plugs_is_refused()
    {
        var driver = DrawnAlongA();

        driver.Send(MoveEnd(WireEndSide.From, new WireEnd([Hole("b1"), Hole("b2")])));

        Assert.Equal(RejectionKeys.CableWrongPlugCount, RejectedKey(driver));
        AssertUnmoved(driver);
    }

    [Fact]
    public void Moving_the_end_of_an_unknown_wire_is_refused()
    {
        var driver = DrawnAlongA();

        driver.Send(MoveEnd(WireEndSide.From, Shifted, placedId: 99));

        Assert.Equal(RejectionKeys.NoSuchWire, RejectedKey(driver));
    }

    [Fact]
    public void Moving_an_end_is_one_undo_step_and_the_holes_follow_undo_and_redo()
    {
        var driver = DrawnAlongA();
        driver.Send(MoveEnd(WireEndSide.From, Shifted));
        Assert.Equal(UndoKeys.MoveWireEnd, driver.Slice().Undo.NextUndo!.Key);
        var build = driver.Career.MainWorkbench.Build;

        driver.Send(id => new Undo(id));
        AssertUnmoved(driver);
        Assert.Equal(CableId, build.Occupant(Board, "a1"));
        Assert.True(build.IsFree(Board, "a4"));

        driver.Send(id => new Redo(id));
        Assert.Equal(Shifted, Assert.Single(driver.Slice().Topology.Wires).Wire.From);
        Assert.True(build.IsFree(Board, "a1"));
        Assert.Equal(CableId, build.Occupant(Board, "a4"));
    }

    [Fact]
    public void An_end_moved_where_it_is_takes_no_undo_step()
    {
        var driver = DrawnAlongA();

        driver.Send(MoveEnd(WireEndSide.From, Row));

        Assert.Equal(UndoKeys.AddWire, driver.Slice().Undo.NextUndo!.Key);
    }

    private static void AssertUnmoved(LoopDriver driver) =>
        Assert.Equal(Row, Assert.Single(driver.Slice().Topology.Wires, wire => wire.Wire.Id == CableId).Wire.From);
}
