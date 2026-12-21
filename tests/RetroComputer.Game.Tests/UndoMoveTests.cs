using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Simulation;
using static RetroComputer.Game.Tests.LoopDriver;

namespace RetroComputer.Game.Tests;

/// <summary>Undo and redo of <see cref="MovePart"/>: a part moved or turned, and a breadboard moved with what it carries.</summary>
public sealed class UndoMoveTests
{
    private const int Knob = 5, Low = 7;

    private static LoopDriver WithKnob(Orientation orientation = Orientation.None)
    {
        var driver = new LoopDriver();
        driver.Send(id => new PlacePart(id, Knob, TestParts.Knob.Id, "good", new WorkbenchPoint(300, 400), null, orientation));
        driver.Slice();
        return driver;
    }

    private static PlacedPart Knobbed(LoopDriver driver) => driver.Slice().Topology.Parts.Single(part => part.Part.Id == Knob).Part;

    [Fact]
    public void Undoing_a_move_puts_the_part_where_it_was_and_redoing_puts_it_at_the_new_place()
    {
        var driver = WithKnob();
        driver.Send(id => new MovePart(id, Knob, new WorkbenchPoint(900, 100)));
        Assert.Equal(new WorkbenchPoint(900, 100), Knobbed(driver).Position);

        driver.Send(id => new Undo(id));
        Assert.Equal(new WorkbenchPoint(300, 400), Knobbed(driver).Position);
        var undone = Assert.IsType<Undone>(Assert.Single(driver.Events()));
        Assert.Equal(UndoKeys.MovePart, undone.Step.Key);

        driver.Send(id => new Redo(id));
        Assert.Equal(new WorkbenchPoint(900, 100), Knobbed(driver).Position);
        Assert.Equal(UndoKeys.MovePart, Assert.IsType<Redone>(Assert.Single(driver.Events())).Step.Key);
    }

    [Fact]
    public void Each_quarter_turn_is_a_step_and_undoing_gives_back_the_orientation_from_before_it()
    {
        var driver = WithKnob();
        var turn = Orientation.None;
        for (var i = 0; i < 3; i++)
        {
            turn = turn.Turned(1);
            var orientation = turn;
            driver.Send(id => new MovePart(id, Knob, new WorkbenchPoint(300, 400), null, orientation));
        }
        Assert.Equal(Orientation.ThreeQuarters, Knobbed(driver).Orientation);

        foreach (var expected in new[] { Orientation.Half, Orientation.Quarter, Orientation.None })
        {
            driver.Send(id => new Undo(id));
            Assert.Equal(expected, Knobbed(driver).Orientation);
            Assert.Equal(UndoKeys.RotatePart, Assert.IsType<Undone>(Assert.Single(driver.Events())).Step.Key);
        }
        Assert.Equal(UndoKeys.PlacePart, driver.Slice().Undo.NextUndo!.Key);

        driver.Send(id => new Redo(id));
        Assert.Equal(Orientation.Quarter, Knobbed(driver).Orientation);
    }

    [Fact]
    public void Undoing_the_move_of_a_breadboard_brings_back_what_it_carries_in_one_step()
    {
        var driver = new LoopDriver();
        driver.Send(id => new PlacePart(id, Board, TestParts.Board.Id, null, new WorkbenchPoint(10, 20)));
        driver.Send(id => new PlacePart(id, Low, TestParts.Low.Id, null, default, [new(1, Board, "a3")]));
        var before = driver.Slice().Topology.Parts.Select(part => (part.Part.Id, part.Part.Position, part.Part.PlantedPins)).ToList();
        driver.Send(id => new MovePart(id, Board, new WorkbenchPoint(500, 600)));
        var moved = driver.Slice().Topology.Parts.Select(part => (part.Part.Id, part.Part.Position)).ToList();
        Assert.Equal(new WorkbenchPoint(500, 600), moved.Single(part => part.Id == Board).Position);
        Assert.NotEqual(before.Single(part => part.Id == Low).Position, moved.Single(part => part.Id == Low).Position);

        driver.Send(id => new Undo(id));
        var undone = driver.Slice();
        Assert.Equal(before, undone.Topology.Parts.Select(part => (part.Part.Id, part.Part.Position, part.Part.PlantedPins)).ToList());
        Assert.Equal(2, undone.Topology.Parts.Length);

        driver.Send(id => new Redo(id));
        Assert.Equal(moved, driver.Slice().Topology.Parts.Select(part => (part.Part.Id, part.Part.Position)).ToList());
    }

    [Fact]
    public void Dropping_a_part_where_it_was_stacks_nothing_and_keeps_the_redo()
    {
        var driver = WithKnob();
        driver.Send(id => new MovePart(id, Knob, new WorkbenchPoint(900, 100)));
        driver.Send(id => new Undo(id));
        var before = driver.Slice().Undo;
        Assert.True(before.CanRedo);

        driver.Send(id => new MovePart(id, Knob, new WorkbenchPoint(300, 400)));
        var after = driver.Slice();

        Assert.Same(before, after.Undo);
        Assert.True(after.Undo.CanRedo);
        driver.Send(id => new Redo(id));
        Assert.Equal(new WorkbenchPoint(900, 100), Knobbed(driver).Position);
    }
}
