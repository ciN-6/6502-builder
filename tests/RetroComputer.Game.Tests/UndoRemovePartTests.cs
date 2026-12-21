using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Simulation;
using static RetroComputer.Game.Tests.LoopDriver;

namespace RetroComputer.Game.Tests;

/// <summary>Undoing and redoing the removal of a part: it comes back exactly as it was, and no control is set back.</summary>
public sealed class UndoRemovePartTests
{
    private const int Lever = 5, Chip = 21, Other = 6;

    private static LoopDriver WithLever(string grade = "pro", Orientation orientation = Orientation.Half)
    {
        var career = TestParts.Career();
        career.Inventory.Add(TestParts.Lever.Id, grade);
        var driver = new LoopDriver(career);
        driver.Send(id => new PlacePart(id, Lever, TestParts.Lever.Id, grade, new WorkbenchPoint(120, 340), null, orientation));
        driver.Send(id => new SetControl(id, Lever, "level", 2));
        driver.Slice();
        Assert.Empty(driver.Events());
        return driver;
    }

    private static LoopDriver WithChip()
    {
        var driver = new LoopDriver();
        driver.Career.Inventory.Add(TestParts.Memory.Id);
        driver.Send(id => new PlacePart(id, Board, TestParts.Board.Id, null, default));
        driver.Send(id => new PlacePart(id, Chip, TestParts.Memory.Id, null, default, [new(1, Board, "a1"), new(2, Board, "c1")]));
        driver.Slice();
        driver.Career.MainWorkbench.Build.SetContent(Chip, [1, 2, 3, 4]);
        return driver;
    }

    [Fact]
    public void An_undone_removal_gives_back_the_part_under_its_id_orientation_grade_and_position_and_takes_its_copy()
    {
        var driver = WithLever();
        var placed = driver.Slice().Topology.Parts.Single(part => part.Part.Id == Lever).Part;
        driver.Send(id => new RemovePart(id, Lever));
        var removed = driver.Slice();
        Assert.Empty(removed.Topology.Parts);
        Assert.Equal(1, removed.Career.Copies(TestParts.Lever.Id, "pro"));

        driver.Send(id => new Undo(id));
        var back = driver.Slice();

        var part = Assert.Single(back.Topology.Parts);
        Assert.Equal(placed, part.Part);
        Assert.Equal(Orientation.Half, part.Part.Orientation);
        Assert.Equal("pro", part.Part.Grade);
        Assert.Equal(0, back.Career.Copies(TestParts.Lever.Id, "pro"));
        Assert.Equal(UndoKeys.RemovePart, back.Undo.NextRedo!.Key);
    }

    [Fact]
    public void An_undone_removal_gives_back_the_controls_bytes_and_source_of_the_part()
    {
        var driver = WithLever();
        Assert.Equal([2, 0], driver.Slice().Topology.Parts.Single().ControlValues);
        driver.Send(id => new RemovePart(id, Lever));
        driver.Send(id => new Undo(id));
        Assert.Equal([2, 0], driver.Slice().Topology.Parts.Single().ControlValues);

        var chips = WithChip();
        chips.Career.MainWorkbench.Build.SetSource(Chip, new ChipSource("8000 01 02", false));
        var bytes = chips.Career.MainWorkbench.Build.Content(Chip).ToArray();
        chips.Send(id => new RemovePart(id, Chip));
        chips.Slice();
        Assert.False(chips.Career.MainWorkbench.Build.HasId(Chip));

        chips.Send(id => new Undo(id));
        var back = chips.Slice();

        Assert.Contains(back.Topology.Parts, part => part.Part.Id == Chip);
        Assert.Equal(bytes, chips.Career.MainWorkbench.Build.Content(Chip).ToArray());
        Assert.Equal(new ChipSource("8000 01 02", false), chips.Career.MainWorkbench.Build.Source(Chip));
        Assert.Equal([new PlantedPin(1, Board, "a1"), new PlantedPin(2, Board, "c1")], back.Topology.Parts.Single(part => part.Part.Id == Chip).Part.PlantedPins);
    }

    [Fact]
    public void A_part_redone_back_off_keeps_the_controls_set_after_the_undo_that_gave_it_back_and_gives_the_copy_back()
    {
        var driver = WithLever();
        driver.Send(id => new RemovePart(id, Lever));
        driver.Send(id => new Undo(id));
        driver.Send(id => new SetControl(id, Lever, "level", 1));
        driver.Send(id => new Redo(id));
        var gone = driver.Slice();
        Assert.Empty(gone.Topology.Parts);
        Assert.Equal(1, gone.Career.Copies(TestParts.Lever.Id, "pro"));

        driver.Send(id => new Undo(id));
        var back = driver.Slice();

        Assert.Equal([1, 0], back.Topology.Parts.Single().ControlValues);
    }

    [Fact]
    public void An_undo_never_sets_back_a_control_of_a_part_that_stays()
    {
        var driver = WithLever();
        driver.Send(id => new MovePart(id, Lever, new WorkbenchPoint(500, 500)));
        driver.Send(id => new SetControl(id, Lever, "level", 0));

        driver.Send(id => new Undo(id));
        var undone = driver.Slice().Topology.Parts.Single();
        Assert.Equal([0, 0], undone.ControlValues);
        Assert.Equal(new WorkbenchPoint(120, 340), undone.Part.Position);

        driver.Send(id => new SetControl(id, Lever, "level", 1));
        driver.Send(id => new Redo(id));
        Assert.Equal([1, 0], driver.Slice().Topology.Parts.Single().ControlValues);
    }
}
