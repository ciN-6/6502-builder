using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Simulation;
using static RetroComputer.Game.Tests.LoopDriver;

namespace RetroComputer.Game.Tests;

/// <summary>Undoing and redoing a chip moved into the programmer and a chip written from the Editor.</summary>
public sealed class UndoChipTests
{
    private const int Programmer = 20, Chip = 21;

    private static LoopDriver Driver()
    {
        var career = TestParts.Career();
        career.Inventory.Add(TestParts.Memory.Id, 2);
        career.Inventory.Add(TestParts.Programmer.Id);
        var driver = new LoopDriver(career);
        driver.Send(id => new PlacePart(id, Board, TestParts.Board.Id, null, default));
        driver.Send(id => new PlacePart(id, Programmer, TestParts.Programmer.Id, null, new WorkbenchPoint(1000, 2000)));
        driver.Send(id => new PlacePart(id, Chip, TestParts.Memory.Id, null, default, [new(1, Board, "a1"), new(2, Board, "c1")]));
        driver.Slice();
        Assert.Empty(driver.Events());
        return driver;
    }

    private static LoopDriver Socketed()
    {
        var driver = Driver();
        driver.Send(id => new MoveChipToProgrammer(id, Chip, Programmer));
        driver.Slice();
        return driver;
    }

    private static Build Build(LoopDriver driver) => driver.Career.MainWorkbench.Build;

    [Fact]
    public void Undoing_the_move_into_the_programmer_puts_the_chip_back_where_it_was_and_redoing_puts_it_in_again()
    {
        var driver = Driver();
        var before = Build(driver).TryGetPart(Chip, out var placed) ? placed : null;
        driver.Send(id => new MoveChipToProgrammer(id, Chip, Programmer));
        var moved = driver.Slice();
        Assert.Equal(UndoKeys.MoveChipToProgrammer, moved.Undo.NextUndo!.Key);

        driver.Send(id => new Undo(id));
        var undone = driver.Slice();
        Assert.Empty(driver.Events().OfType<Rejected>());
        Build(driver).TryGetPart(Chip, out var back);
        Assert.Equal(before!.Position, back!.Position);
        Assert.Equal(before.PlantedPins, back.PlantedPins);
        Assert.Null(back.Socket);
        Assert.False(Build(driver).TryGetSocketed(Programmer, out _));
        Assert.False(Build(driver).IsFree(Board, "a1"));
        Assert.Equal(UndoKeys.MoveChipToProgrammer, undone.Undo.NextRedo!.Key);

        driver.Send(id => new Redo(id));
        driver.Slice();
        Assert.True(Build(driver).TryGetSocketed(Programmer, out var held));
        Assert.Equal(Chip, held.Id);
        Assert.True(Build(driver).IsFree(Board, "a1"));
    }

    [Fact]
    public void Putting_a_chip_from_the_inventory_in_the_socket_is_one_step_undone_back_to_the_inventory_and_redone()
    {
        var driver = Driver();
        var count = driver.Career.Inventory.Count(TestParts.Memory.Id);
        driver.Send(id => new PlaceChipInProgrammer(id, 30, TestParts.Memory.Id, null, Programmer));
        var placed = driver.Slice();
        Assert.Equal(UndoKeys.MoveChipToProgrammer, placed.Undo.NextUndo!.Key);
        Assert.Equal(count - 1, driver.Career.Inventory.Count(TestParts.Memory.Id));

        driver.Send(id => new Undo(id));
        driver.Slice();
        Assert.Empty(driver.Events().OfType<Rejected>());
        Assert.False(Build(driver).TryGetPart(30, out _));
        Assert.False(Build(driver).TryGetSocketed(Programmer, out _));
        Assert.Equal(count, driver.Career.Inventory.Count(TestParts.Memory.Id));

        driver.Send(id => new Redo(id));
        driver.Slice();
        Assert.True(Build(driver).TryGetSocketed(Programmer, out var held));
        Assert.Equal(30, held.Id);
        Assert.Equal(count - 1, driver.Career.Inventory.Count(TestParts.Memory.Id));
    }

    [Fact]
    public void Undoing_a_write_gives_the_old_bytes_and_source_back_and_redoing_the_new_ones_the_Editor_untouched()
    {
        var driver = Socketed();
        driver.Send(id => new WriteEditorBytes(id, 0, [1, 2, 3]));
        driver.Send(id => new SetEditorSource(id, "old"));
        driver.Send(id => new WriteChipFromEditor(id, Programmer));
        driver.Slice();
        var old = Build(driver).Content(Chip).ToArray();
        driver.Send(id => new WriteEditorBytes(id, 0, [9, 8, 7]));
        driver.Send(id => new SetEditorSource(id, "new"));
        driver.Send(id => new WriteChipFromEditor(id, Programmer));
        var written = driver.Slice();
        var young = Build(driver).Content(Chip).ToArray();
        var youngSource = Build(driver).Source(Chip);
        Assert.Equal(UndoKeys.WriteChipFromEditor, written.Undo.NextUndo!.Key);
        Assert.NotEqual(old, young);
        var image = driver.Career.Editor.Bytes.ToArray();

        driver.Send(id => new Undo(id));
        driver.Slice();
        Assert.Equal(old, Build(driver).Content(Chip).ToArray());
        Assert.Equal("old", Build(driver).Source(Chip)!.Text);
        Assert.Equal(image, driver.Career.Editor.Bytes.ToArray());
        Assert.Equal("new", driver.Career.EditorSource);

        driver.Send(id => new Redo(id));
        driver.Slice();
        Assert.Equal(young, Build(driver).Content(Chip).ToArray());
        Assert.Equal(youngSource, Build(driver).Source(Chip));
        Assert.Equal(image, driver.Career.Editor.Bytes.ToArray());
        Assert.Equal("new", driver.Career.EditorSource);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Writing_from_the_Editor_breaks_the_trial_and_recompiles(bool powered)
    {
        var driver = Socketed();
        if (powered) driver.Send(id => new SetPower(id, On: true));
        driver.Slice();
        var before = driver.Slice();
        driver.Send(id => new WriteEditorBytes(id, 0, [1, 2, 3]));
        driver.Send(id => new WriteChipFromEditor(id, Programmer));
        var after = driver.Slice();

        if (powered) Assert.True(after.TrialsBrokenAt > before.TrialsBrokenAt);
        Assert.True(after.Topology.Version > before.Topology.Version);
    }

    [Fact]
    public void Writing_identical_bytes_and_source_again_stacks_nothing_and_keeps_the_redo()
    {
        var driver = Socketed();
        driver.Send(id => new WriteEditorBytes(id, 0, [1, 2, 3]));
        driver.Send(id => new SetEditorSource(id, "src"));
        driver.Send(id => new WriteChipFromEditor(id, Programmer));
        driver.Slice();
        driver.Send(id => new WriteEditorBytes(id, 0, [4]));
        driver.Send(id => new WriteChipFromEditor(id, Programmer));
        driver.Slice();
        driver.Send(id => new Undo(id));
        var undone = driver.Slice();
        Assert.NotNull(undone.Undo.NextRedo);
        var broken = undone.TrialsBrokenAt;

        driver.Send(id => new WriteEditorBytes(id, 0, [1, 2, 3]));
        driver.Send(id => new WriteChipFromEditor(id, Programmer));
        var same = driver.Slice();
        Assert.NotNull(same.Undo.NextRedo);
        var before = same.Undo;

        driver.Send(id => new WriteChipFromEditor(id, Programmer));
        var again = driver.Slice();
        Assert.Equal(before.NextUndo, again.Undo.NextUndo);
        Assert.NotNull(again.Undo.NextRedo);
        Assert.Equal(same.TrialsBrokenAt, again.TrialsBrokenAt);
    }
}
