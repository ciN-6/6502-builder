using System.Text.Json.Nodes;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Simulation;
using static RetroComputer.Game.Tests.LoopDriver;

namespace RetroComputer.Game.Tests;

/// <summary>
/// <see cref="RenamePart"/>: the <b>Name</b> a player gives a placed part. Kept by the build and the save, shown through the
/// topology, never an undo step, never breaking the trial, followed by the part wherever it goes and lost when it goes back to
/// the inventory, unless an undo brings it back.
/// </summary>
public sealed class RenamePartTests : IDisposable
{
    private const int Lever = 5, Other = 6, Chip = 21, Programmer = 20;

    private readonly TemporaryFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    private static LoopDriver WithLever()
    {
        var career = TestParts.Career();
        career.Inventory.Add(TestParts.Lever.Id, "pro", 2);
        var driver = new LoopDriver(career);
        driver.Send(id => new PlacePart(id, Lever, TestParts.Lever.Id, "pro", default));
        driver.Send(id => new PlacePart(id, Other, TestParts.Lever.Id, "pro", new WorkbenchPoint(900, 0)));
        driver.Slice();
        return driver;
    }

    private static string? NameOf(Snapshot snapshot, int id) => snapshot.Topology.Parts.Single(part => part.Part.Id == id).Part.Name;

    private static string? BuildNameOf(LoopDriver driver, int id) =>
        driver.Career.MainWorkbench.Build.TryGetPart(id, out var part) ? part.Name : throw new InvalidOperationException();

    [Fact]
    public void A_part_renamed_shows_its_name_in_the_topology_and_keeps_it_in_the_build()
    {
        var driver = WithLever();

        driver.Send(id => new RenamePart(id, Lever, "Reset"));
        var snapshot = driver.Slice();

        Assert.Equal("Reset", NameOf(snapshot, Lever));
        Assert.Null(NameOf(snapshot, Other));
        Assert.Equal("Reset", BuildNameOf(driver, Lever));
        Assert.Empty(driver.Events());
    }

    [Theory]
    [InlineData("  Reset  ", "Reset")]
    [InlineData("a b  c", "a b  c")]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData("123456789012345678901234", "123456789012345678901234")]
    [InlineData("1234567890123456789012345", "123456789012345678901234")]
    [InlineData("   Reset the whole machine again   ", "Reset the whole machine")]
    public void A_name_is_trimmed_cut_to_24_characters_and_an_empty_one_gives_the_model_s_name_back(string typed, string? kept)
    {
        var driver = WithLever();

        driver.Send(id => new RenamePart(id, Lever, "First"));
        driver.Send(id => new RenamePart(id, Lever, typed));
        var snapshot = driver.Slice();

        // The cut is made after the trim, and a space it leaves at the end goes too.
        Assert.Equal(kept, NameOf(snapshot, Lever));
    }

    [Fact]
    public void Two_parts_may_have_the_same_name()
    {
        var driver = WithLever();

        driver.Send(id => new RenamePart(id, Lever, "Reset"));
        driver.Send(id => new RenamePart(id, Other, "Reset"));
        var snapshot = driver.Slice();

        Assert.Equal(("Reset", "Reset"), (NameOf(snapshot, Lever), NameOf(snapshot, Other)));
        Assert.Empty(driver.Events());
    }

    [Fact]
    public void A_part_a_test_declares_nothing_for_can_be_renamed()
    {
        var driver = new LoopDriver();
        driver.Career.Inventory.Add(TestParts.Inverter.Id);
        driver.Send(id => new PlacePart(id, 3, TestParts.Inverter.Id, null, default));

        driver.Send(id => new RenamePart(id, 3, "Not gate"));
        var snapshot = driver.Slice();

        Assert.Equal("Not gate", NameOf(snapshot, 3));
    }

    [Fact]
    public void A_wire_or_a_part_that_is_not_there_cannot_be_renamed_and_the_refusal_says_so()
    {
        var driver = new LoopDriver();
        driver.Career.Inventory.Add(TestParts.Wire.Id);
        driver.Send(id => new PlacePart(id, Board, TestParts.Board.Id, null, default));
        driver.Send(id => new AddWire(id, 7, TestParts.Wire.Id, null, Hole("a1"), Hole("a2")));
        driver.Slice();

        var wire = driver.Send(id => new RenamePart(id, 7, "Jumper"));
        var missing = driver.Send(id => new RenamePart(id, 99, "Nothing"));
        driver.Slice();

        var rejected = driver.Events().OfType<Rejected>().ToList();
        Assert.Equal([(wire, RejectionKeys.NoSuchPart), (missing, RejectionKeys.NoSuchPart)], rejected.Select(r => (r.CommandId, r.MessageKey)));
        Assert.True(driver.Career.MainWorkbench.Build.TryGetWire(7, out _));
    }

    [Fact]
    public void Renaming_is_no_undo_step_and_an_undo_of_another_change_leaves_the_name_alone()
    {
        var driver = WithLever();
        driver.Send(id => new MovePart(id, Lever, new WorkbenchPoint(300, 0)));
        var moved = driver.Slice();
        var undo = moved.Undo;

        driver.Send(id => new RenamePart(id, Lever, "Reset"));
        var renamed = driver.Slice();

        Assert.Equal(undo.Version, renamed.Undo.Version);
        Assert.Equal(UndoKeys.MovePart, renamed.Undo.NextUndo!.Key);
        Assert.False(renamed.Undo.CanRedo);

        driver.Send(id => new Undo(id));
        var back = driver.Slice();

        Assert.Equal(new WorkbenchPoint(0, 0), back.Topology.Parts.Single(part => part.Part.Id == Lever).Part.Position);
        Assert.Equal("Reset", NameOf(back, Lever));
    }

    [Fact]
    public void Renaming_while_the_power_is_on_does_not_break_the_trial_nor_compile_the_circuit_again()
    {
        var driver = WithLever();
        driver.Send(id => new SetPower(id, On: true));
        for (var slice = 0; slice < 5; slice++)
            driver.Slice();
        var running = driver.Slice();
        Assert.True(running.SimulatedTime > 0);
        var nets = running.Topology.Nets;
        driver.Events();

        driver.Send(id => new RenamePart(id, Lever, "Reset"));
        var renamed = driver.Slice();

        Assert.Equal(running.TrialsBrokenAt, renamed.TrialsBrokenAt);
        Assert.True(renamed.SimulatedTime > running.SimulatedTime);
        Assert.Same(nets, renamed.Topology.Nets);
        Assert.Equal("Reset", NameOf(renamed, Lever));
        Assert.Empty(driver.Events());
    }

    [Fact]
    public void A_part_moved_keeps_its_name_and_so_does_a_chip_moved_into_the_programmer_and_out_of_it()
    {
        var career = TestParts.Career();
        career.Inventory.Add(TestParts.Memory.Id);
        career.Inventory.Add(TestParts.Programmer.Id);
        var driver = new LoopDriver(career);
        driver.Send(id => new PlacePart(id, Board, TestParts.Board.Id, null, default));
        driver.Send(id => new PlacePart(id, Programmer, TestParts.Programmer.Id, null, new WorkbenchPoint(1000, 2000)));
        driver.Send(id => new PlacePart(id, Chip, TestParts.Memory.Id, null, default, [new(1, Board, "a1"), new(2, Board, "c1")]));
        driver.Send(id => new RenamePart(id, Chip, "Program"));
        driver.Slice();

        driver.Send(id => new MoveChipToProgrammer(id, Chip, Programmer));
        var inside = driver.Slice();
        Assert.Equal(Programmer, inside.Topology.Parts.Single(part => part.Part.Id == Chip).Part.Socket);
        Assert.Equal("Program", NameOf(inside, Chip));

        driver.Send(id => new MovePart(id, Chip, default, [new(1, Board, "a1"), new(2, Board, "c1")]));
        var out_ = driver.Slice();
        Assert.Empty(driver.Events());
        Assert.Null(out_.Topology.Parts.Single(part => part.Part.Id == Chip).Part.Socket);
        Assert.Equal("Program", NameOf(out_, Chip));
    }

    [Fact]
    public void A_part_back_in_the_inventory_loses_its_name_an_undo_of_its_removal_gives_it_back_and_a_new_copy_has_none()
    {
        var driver = WithLever();
        driver.Send(id => new RenamePart(id, Lever, "Reset"));
        driver.Send(id => new RemovePart(id, Lever));
        var removed = driver.Slice();
        Assert.DoesNotContain(removed.Topology.Parts, part => part.Part.Id == Lever);

        driver.Send(id => new Undo(id));
        var undone = driver.Slice();
        Assert.Equal("Reset", NameOf(undone, Lever));

        // Renamed again after the undo, then removed, undone and redone: the name found at each removal is the one that comes back.
        driver.Send(id => new RenamePart(id, Lever, "Run"));
        driver.Send(id => new RemovePart(id, Lever));
        driver.Send(id => new Undo(id));
        Assert.Equal("Run", NameOf(driver.Slice(), Lever));

        driver.Send(id => new RemovePart(id, Lever));
        driver.Slice();
        driver.Send(id => new PlacePart(id, 30, TestParts.Lever.Id, "pro", default));
        var placed = driver.Slice();
        Assert.Null(NameOf(placed, 30));
    }

    [Fact]
    public void An_undo_does_not_set_back_the_name_a_part_had_before_it_was_renamed()
    {
        var driver = WithLever();
        driver.Send(id => new RenamePart(id, Lever, "Old"));
        driver.Send(id => new MovePart(id, Lever, new WorkbenchPoint(300, 0)));
        driver.Slice();
        driver.Send(id => new RenamePart(id, Lever, "New"));
        driver.Slice();

        driver.Send(id => new Undo(id));
        var undone = driver.Slice();
        driver.Send(id => new Redo(id));
        var redone = driver.Slice();

        Assert.Equal(("New", "New"), (NameOf(undone, Lever), NameOf(redone, Lever)));
    }

    [Fact]
    public void A_name_makes_the_round_trip_through_the_save_and_a_part_without_one_saves_none()
    {
        var career = TestParts.Career();
        var build = career.MainWorkbench.Build;
        build.Add(new PlacedPart(1, TestParts.Board.Id, null, default, []));
        build.Add(new PlacedPart(2, TestParts.Memory.Id, null, default, [], Name: "Boot ROM"));
        var data = new DataFolder(_folder.Path);

        data.SaveCareer("career-1", career, TestParts.Registry(), new DateTimeOffset(2025, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var loaded = data.LoadCareer("career-1", TestParts.Registry()).MainWorkbench.Build;

        Assert.True(loaded.TryGetPart(2, out var chip));
        Assert.Equal("Boot ROM", chip.Name);
        Assert.True(loaded.TryGetPart(1, out var board));
        Assert.Null(board.Name);
        var parts = JsonNode.Parse(File.ReadAllText(data.WorkbenchFile("career-1", "main")))!["parts"]!.AsArray();
        Assert.Equal("Boot ROM", (string)parts[1]!["name"]!);
        Assert.False(parts[0]!.AsObject().ContainsKey("name"));
    }

    [Fact]
    public void A_career_saved_before_names_existed_loads_with_no_name()
    {
        var career = TestParts.Career();
        career.MainWorkbench.Build.Add(new PlacedPart(1, TestParts.Memory.Id, null, default, [], Name: "Boot ROM"));
        var data = new DataFolder(_folder.Path);
        data.SaveCareer("career-1", career, TestParts.Registry(), new DateTimeOffset(2025, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var path = data.WorkbenchFile("career-1", "main");
        var workbench = JsonNode.Parse(File.ReadAllText(path))!;
        workbench["parts"]![0]!.AsObject().Remove("name");
        File.WriteAllText(path, workbench.ToJsonString());
        File.Delete(path + ".bak");

        var loaded = data.LoadCareer("career-1", TestParts.Registry()).MainWorkbench.Build;

        Assert.True(loaded.TryGetPart(1, out var chip));
        Assert.Null(chip.Name);
    }

    [Fact]
    public void A_renamed_part_is_saved_by_the_loop_though_the_build_did_not_change()
    {
        var data = new DataFolder(_folder.Path);
        var career = TestParts.Career();
        career.Inventory.Add(TestParts.Lever.Id, "pro");
        var driver = new LoopDriver(career, data: data);
        driver.Send(id => new PlacePart(id, Lever, TestParts.Lever.Id, "pro", default));
        driver.Slice();
        driver.Send(id => new RenamePart(id, Lever, "Reset"));
        driver.Slice();

        driver.Loop.Quit();

        var saved = Directory.GetDirectories(Path.Combine(_folder.Path, "saves")).Select(Path.GetFileName).Max()!;
        var reopened = data.LoadCareer(saved, TestParts.Registry());
        Assert.True(reopened.MainWorkbench.Build.TryGetPart(Lever, out var part));
        Assert.Equal("Reset", part.Name);
    }

    [Fact]
    public void The_description_of_a_step_on_a_named_part_carries_the_name_raw_beside_the_model_key()
    {
        var driver = WithLever();
        driver.Send(id => new RenamePart(id, Lever, "Reset"));
        driver.Slice();

        driver.Send(id => new MovePart(id, Lever, new WorkbenchPoint(300, 0)));
        var snapshot = driver.Slice();

        var step = snapshot.Undo.NextUndo!;
        Assert.Equal(TestParts.Lever.NameKey, step.Argument("part")!.Text);
        Assert.Equal(EventArgument.PlayerName("Reset"), step.Argument(EventArgument.PartNameArgument));
        driver.Send(id => new MovePart(id, Other, new WorkbenchPoint(300, 300)));
        Assert.Null(driver.Slice().Undo.NextUndo!.Argument(EventArgument.PartNameArgument));
    }
}
