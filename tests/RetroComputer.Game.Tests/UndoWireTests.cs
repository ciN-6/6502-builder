using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Simulation;
using static RetroComputer.Game.Tests.LoopDriver;

namespace RetroComputer.Game.Tests;

/// <summary>Undo and redo of what the player does to a wire: draw it, bend it, remove it.</summary>
public sealed class UndoWireTests
{
    private const int WireId = 10;

    private static readonly WorkbenchPoint Bend = new(50, 50);

    /// <summary>A wire sold at two grades.</summary>
    private static readonly PartData FineWire = new(
        "test.fine-wire", "test.part.fine-wire", [], new BoardPackage(), default,
        grades: [new("thin", "test.grade.thin", new Money(5)), new("thick", "test.grade.thick", new Money(9))]);

    private static LoopDriver Driver()
    {
        var driver = new LoopDriver();
        driver.Send(id => new PlacePart(id, Board, TestParts.Board.Id, null, default));
        driver.Slice();
        return driver;
    }

    private static Func<long, Command> Draw(int placedId = WireId, string from = "a1", string to = "b4") =>
        id => new AddWire(id, placedId, TestParts.Wire.Id, null, Hole(from), Hole(to));

    private static PlacedWire TheWire(LoopDriver driver) => Assert.Single(driver.Slice().Topology.Wires).Wire;

    [Fact]
    public void Undoing_the_drawing_of_a_wire_erases_it_and_gives_its_copy_back_and_redoing_draws_it_again()
    {
        var driver = Driver();
        driver.Send(Draw());
        driver.Send(id => new BendWire(id, WireId, [Bend]));
        var drawn = driver.Slice();
        Assert.Equal(9, drawn.Career.Copies(TestParts.Wire.Id));
        driver.Send(id => new Undo(id));
        var bare = driver.Slice();
        Assert.Empty(TheWire(driver).Bends);
        driver.Send(id => new Undo(id));
        var erased = driver.Slice();
        driver.Events();

        Assert.Empty(erased.Topology.Wires);
        Assert.Equal(10, erased.Career.Copies(TestParts.Wire.Id));
        Assert.True(erased.Topology.Version > bare.Topology.Version);

        var redo = driver.Send(id => new Redo(id));
        var redrawn = driver.Slice();
        var wire = Assert.Single(redrawn.Topology.Wires).Wire;
        Assert.Equal(WireId, wire.Id);
        Assert.Equal(Hole("a1"), wire.From);
        Assert.Equal(Hole("b4"), wire.To);
        Assert.Empty(wire.Bends);
        Assert.Equal(9, redrawn.Career.Copies(TestParts.Wire.Id));
        var told = Assert.IsType<Redone>(Assert.Single(driver.Events()));
        Assert.Equal(redo, told.CommandId);
        Assert.Equal(UndoKeys.AddWire, told.Step.Key);
        Assert.Equal(EventArgument.Key("part", TestParts.Wire.NameKey), told.Step.Argument("part"));
    }

    [Fact]
    public void Undoing_a_bend_gives_the_wire_its_earlier_bends_and_redoing_bends_it_again_each_in_one_step()
    {
        var driver = Driver();
        driver.Send(Draw());
        driver.Send(id => new BendWire(id, WireId, [Bend]));
        driver.Send(id => new BendWire(id, WireId, [Bend, new WorkbenchPoint(80, 90)]));
        driver.Slice();
        Assert.Equal(UndoKeys.BendWire, driver.Slice().Undo.NextUndo!.Key);

        driver.Send(id => new Undo(id));
        Assert.Equal([Bend], TheWire(driver).Bends);
        driver.Send(id => new Undo(id));
        Assert.Empty(TheWire(driver).Bends);
        Assert.Equal(UndoKeys.AddWire, driver.Slice().Undo.NextUndo!.Key);
        Assert.Equal(UndoKeys.BendWire, driver.Slice().Undo.NextRedo!.Key);

        driver.Send(id => new Redo(id));
        driver.Send(id => new Redo(id));
        Assert.Equal([Bend, new WorkbenchPoint(80, 90)], TheWire(driver).Bends);
        Assert.Equal(9, driver.Slice().Career.Copies(TestParts.Wire.Id));
    }

    [Fact]
    public void Undoing_and_redoing_a_corner_created_toggled_moved_and_removed_gives_the_points_back_with_their_flag()
    {
        var driver = Driver();
        driver.Send(Draw());
        var bend = new WorkbenchPoint(50, 50);
        var corner = bend with { Corner = true };
        var moved = new WorkbenchPoint(60, 50, true);
        driver.Send(id => new BendWire(id, WireId, [bend]));
        driver.Send(id => new BendWire(id, WireId, [corner]));
        driver.Send(id => new BendWire(id, WireId, [moved]));
        driver.Send(id => new BendWire(id, WireId, []));
        driver.Slice();

        driver.Send(id => new Undo(id));
        Assert.Equal([moved], TheWire(driver).Bends);
        driver.Send(id => new Undo(id));
        Assert.Equal([corner], TheWire(driver).Bends);
        driver.Send(id => new Undo(id));
        Assert.Equal([bend], TheWire(driver).Bends);
        Assert.False(TheWire(driver).Bends[0].Corner);

        driver.Send(id => new Redo(id));
        Assert.Equal([corner], TheWire(driver).Bends);
        Assert.True(TheWire(driver).Bends[0].Corner);
        driver.Send(id => new Redo(id));
        Assert.Equal([moved], TheWire(driver).Bends);
        driver.Send(id => new Redo(id));
        Assert.Empty(TheWire(driver).Bends);
    }

    [Fact]
    public void Undoing_the_removal_of_a_wire_gives_it_back_whole_and_takes_its_copy_again()
    {
        var driver = Driver();
        driver.Send(Draw());
        driver.Send(id => new BendWire(id, WireId, [Bend, new WorkbenchPoint(1, 2)]));
        var drawn = TheWire(driver);
        driver.Send(id => new RemoveWire(id, WireId));
        var removed = driver.Slice();
        Assert.Empty(removed.Topology.Wires);
        Assert.Equal(10, removed.Career.Copies(TestParts.Wire.Id));
        Assert.Equal(UndoKeys.RemoveWire, removed.Undo.NextUndo!.Key);
        driver.Events();

        driver.Send(id => new Undo(id));
        var back = driver.Slice();
        Assert.Equal(drawn, Assert.Single(back.Topology.Wires).Wire);
        Assert.Equal(9, back.Career.Copies(TestParts.Wire.Id));
        var told = Assert.IsType<Undone>(Assert.Single(driver.Events()));
        Assert.Equal(UndoKeys.RemoveWire, told.Step.Key);

        driver.Send(id => new Redo(id));
        var again = driver.Slice();
        Assert.Empty(again.Topology.Wires);
        Assert.Equal(10, again.Career.Copies(TestParts.Wire.Id));
    }

    [Fact]
    public void A_wire_given_back_holds_its_two_holes_again()
    {
        var driver = Driver();
        driver.Send(Draw());
        driver.Send(id => new RemoveWire(id, WireId));
        driver.Send(id => new Undo(id));
        driver.Slice();
        Assert.False(driver.Career.MainWorkbench.Build.IsFree(Board, "a1"));
        Assert.False(driver.Career.MainWorkbench.Build.IsFree(Board, "b4"));

        driver.Send(id => new Undo(id));
        driver.Slice();
        Assert.True(driver.Career.MainWorkbench.Build.IsFree(Board, "a1"));
        Assert.True(driver.Career.MainWorkbench.Build.IsFree(Board, "b4"));
    }

    [Fact]
    public void A_bend_that_changes_nothing_stacks_nothing_and_keeps_the_redo()
    {
        var driver = Driver();
        driver.Send(Draw());
        driver.Send(id => new BendWire(id, WireId, [Bend]));
        driver.Send(id => new BendWire(id, WireId, [new WorkbenchPoint(7, 7)]));
        driver.Send(id => new Undo(id));
        var before = driver.Slice();
        Assert.True(before.Undo.CanRedo);

        driver.Send(id => new BendWire(id, WireId, [Bend]));
        var after = driver.Slice();

        Assert.Same(before.Undo, after.Undo);
        Assert.True(after.Undo.CanRedo);
        driver.Send(id => new Undo(id));
        driver.Send(id => new Undo(id));
        Assert.Empty(driver.Slice().Topology.Wires);
    }

    [Fact]
    public void A_wire_bent_that_has_no_bends_to_change_stacks_nothing()
    {
        var driver = Driver();
        driver.Send(Draw());
        var before = driver.Slice().Undo;

        driver.Send(id => new BendWire(id, WireId, []));

        Assert.Same(before, driver.Slice().Undo);
    }

    [Fact]
    public void A_refused_wire_command_stacks_nothing()
    {
        var driver = Driver();
        driver.Send(Draw());
        var before = driver.Slice().Undo;

        driver.Send(Draw(11, "a1", "a1"));
        driver.Send(id => new BendWire(id, 99, [Bend]));
        driver.Send(id => new RemoveWire(id, 99));

        Assert.Same(before, driver.Slice().Undo);
        Assert.Equal(3, driver.Events().OfType<Rejected>().Count());
    }

    [Fact]
    public void A_wire_of_a_grade_comes_back_with_its_grade_and_its_copy_goes_to_that_grade()
    {
        var registry = TestParts.Registry();
        registry.Register(FineWire);
        var career = TestParts.Career();
        career.Inventory.Add(FineWire.Id, "thin", 1);
        career.Inventory.Add(FineWire.Id, "thick", 1);
        var clock = new ManualClock();
        var loop = new LogicLoop(registry, career, clock);
        long next = 1;
        void Send(Func<long, Command> command) => loop.Send(command(next++));
        Snapshot Slice()
        {
            clock.Advance(TimeSpan.FromMilliseconds(4));
            loop.RequestSnapshot();
            loop.RunSlice();
            Assert.True(loop.TryTakeSnapshot(out var snapshot));
            return snapshot;
        }

        Send(id => new PlacePart(id, Board, TestParts.Board.Id, null, default));
        Send(id => new AddWire(id, WireId, FineWire.Id, "thick", Hole("a1"), Hole("b4")));
        Send(id => new BendWire(id, WireId, [Bend]));
        var drawn = Slice();
        var wire = Assert.Single(drawn.Topology.Wires).Wire;
        Assert.Equal("thick", wire.Grade);
        Assert.Equal(0, drawn.Career.Copies(FineWire.Id, "thick"));
        Assert.Equal(1, drawn.Career.Copies(FineWire.Id, "thin"));

        Send(id => new RemoveWire(id, WireId));
        Assert.Equal(1, Slice().Career.Copies(FineWire.Id, "thick"));
        Send(id => new Undo(id));
        var back = Slice();
        Assert.Equal(wire, Assert.Single(back.Topology.Wires).Wire);
        Assert.Equal(0, back.Career.Copies(FineWire.Id, "thick"));
        Assert.Equal(1, back.Career.Copies(FineWire.Id, "thin"));

        Send(id => new Undo(id));
        Send(id => new Undo(id));
        var erased = Slice();
        Assert.Empty(erased.Topology.Wires);
        Assert.Equal(1, erased.Career.Copies(FineWire.Id, "thick"));
        Assert.Equal(1, erased.Career.Copies(FineWire.Id, "thin"));
    }
}
