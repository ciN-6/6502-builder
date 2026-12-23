using System.Collections.Immutable;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Simulation;
using static RetroComputer.Game.Tests.LoopDriver;

namespace RetroComputer.Game.Tests;

/// <summary>
/// Undo and redo of the build, through the three channels: an undo step takes back exactly what one change to the build
/// did, copies moving between the build and the inventory, and nothing else of the career moving.
/// </summary>
public sealed class UndoTests : IDisposable
{
    private const int Knob = 5;

    private readonly TemporaryFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    private static Func<long, Command> PlaceKnob(int placedId = Knob, Orientation orientation = Orientation.None) =>
        id => new PlacePart(id, placedId, TestParts.Knob.Id, "good", new WorkbenchPoint(300, 400), null, orientation);

    private static Func<long, Command> PlaceLow(int placedId, string hole) =>
        id => new PlacePart(id, placedId, TestParts.Low.Id, null, default, [new(1, Board, hole)]);

    [Fact]
    public void Undoing_a_placement_takes_the_part_off_and_puts_its_copy_back_at_its_grade()
    {
        var driver = new LoopDriver();
        driver.Send(PlaceKnob());
        var placed = driver.Slice();
        Assert.Equal(0, placed.Career.Copies(TestParts.Knob.Id, "good"));

        var undo = driver.Send(id => new Undo(id));
        var undone = driver.Slice();

        Assert.Empty(undone.Topology.Parts);
        Assert.True(undone.Topology.Version > placed.Topology.Version);
        Assert.Equal(1, undone.Career.Copies(TestParts.Knob.Id, "good"));
        var events = driver.Events();
        var told = Assert.IsType<Undone>(Assert.Single(events));
        Assert.Equal(undo, told.CommandId);
        Assert.Equal(UndoKeys.PlacePart, told.Step.Key);
        Assert.Equal(EventArgument.Key("part", TestParts.Knob.NameKey), told.Step.Argument("part"));
    }

    [Fact]
    public void Redoing_a_placement_puts_the_part_back_under_the_same_id_and_takes_its_copy_again()
    {
        var driver = new LoopDriver();
        driver.Send(id => new PlacePart(id, Board, TestParts.Board.Id, null, default));
        driver.Send(PlaceLow(7, "a3"));
        var placed = driver.Slice().Topology;
        driver.Send(id => new Undo(id));
        driver.Slice();
        driver.Events();

        var redo = driver.Send(id => new Redo(id));
        var redone = driver.Slice();

        Assert.Equal(placed.Parts.Select(part => part.Part.Id), redone.Topology.Parts.Select(part => part.Part.Id));
        var low = redone.Topology.Parts.Single(part => part.Part.Id == 7).Part;
        Assert.Equal(placed.Parts.Single(part => part.Part.Id == 7).Part with { PlantedPins = [] }, low with { PlantedPins = [] });
        Assert.Equal([new PlantedPin(1, Board, "a3")], low.PlantedPins);
        Assert.Equal(1, redone.Career.Copies(TestParts.Low.Id));
        var told = Assert.IsType<Redone>(Assert.Single(driver.Events()));
        Assert.Equal(redo, told.CommandId);
        Assert.Equal(UndoKeys.PlacePart, told.Step.Key);
        Assert.Equal(EventArgument.Key("part", TestParts.Low.NameKey), told.Step.Argument("part"));
    }

    [Fact]
    public void A_part_placed_again_by_a_redo_keeps_its_grade_and_its_orientation()
    {
        var driver = new LoopDriver();
        driver.Send(PlaceKnob(orientation: Orientation.Quarter));
        var placed = driver.Slice().Topology.Parts.Single().Part;
        driver.Send(id => new Undo(id));
        driver.Send(id => new Redo(id));
        var redone = driver.Slice();

        Assert.Equal(placed with { PlantedPins = [] }, redone.Topology.Parts.Single().Part with { PlantedPins = [] });
        Assert.Equal(Orientation.Quarter, redone.Topology.Parts.Single().Part.Orientation);
        Assert.Equal("good", redone.Topology.Parts.Single().Part.Grade);
    }

    [Fact]
    public void Steps_are_undone_last_first_and_redone_in_order()
    {
        var driver = new LoopDriver();
        driver.Send(id => new PlacePart(id, Board, TestParts.Board.Id, null, default));
        driver.Send(PlaceLow(7, "a3"));
        driver.Send(PlaceLow(8, "a4"));
        driver.Slice();

        driver.Send(id => new Undo(id));
        Assert.Equal([Board, 7], driver.Slice().Topology.Parts.Select(part => part.Part.Id));
        driver.Send(id => new Undo(id));
        driver.Send(id => new Undo(id));
        Assert.Empty(driver.Slice().Topology.Parts);
        driver.Send(id => new Redo(id));
        driver.Send(id => new Redo(id));
        Assert.Equal([Board, 7], driver.Slice().Topology.Parts.Select(part => part.Part.Id));
        Assert.Equal(5, driver.Events().Count);
    }

    [Fact]
    public void The_undo_summary_says_what_an_undo_and_a_redo_would_take_back_and_changes_only_with_the_steps()
    {
        var driver = new LoopDriver();
        var empty = driver.Slice().Undo;
        Assert.False(empty.CanUndo);
        Assert.False(empty.CanRedo);
        Assert.Same(empty, driver.Slice().Undo);

        driver.Send(PlaceKnob());
        var placed = driver.Slice().Undo;
        Assert.True(placed.Version > empty.Version);
        Assert.True(placed.CanUndo);
        Assert.False(placed.CanRedo);
        Assert.Equal(UndoKeys.PlacePart, placed.NextUndo!.Key);
        Assert.Equal(EventArgument.Key("part", TestParts.Knob.NameKey), placed.NextUndo.Argument("part"));

        driver.Send(id => new SetControl(id, Knob, "mode", 1));
        Assert.Same(placed, driver.Slice().Undo);

        driver.Send(id => new Undo(id));
        var undone = driver.Slice().Undo;
        Assert.True(undone.Version > placed.Version);
        Assert.False(undone.CanUndo);
        Assert.True(undone.CanRedo);
        Assert.Equal(UndoKeys.PlacePart, undone.NextRedo!.Key);
    }

    [Fact]
    public void Undo_or_redo_with_nothing_to_take_back_does_nothing_and_says_nothing()
    {
        var driver = new LoopDriver();
        driver.PlaceInverterCircuit();
        driver.Send(id => new Redo(id));
        var before = driver.Slice();

        driver.Send(id => new Undo(id));
        driver.Send(id => new Undo(id));
        driver.Send(id => new Undo(id));
        driver.Send(id => new Undo(id));
        driver.Send(id => new Redo(id));
        driver.Send(id => new Redo(id));
        driver.Send(id => new Redo(id));
        driver.Send(id => new Redo(id));
        var after = driver.Slice();

        Assert.Equal(3, after.Topology.Parts.Length);
        var events = driver.Events();
        Assert.Equal(3, events.OfType<Undone>().Count());
        Assert.Equal(3, events.OfType<Redone>().Count());
        Assert.Equal(6, events.Count);
        Assert.Equal(before.Topology.Parts.Select(part => part.Part), after.Topology.Parts.Select(part => part.Part));
    }

    [Fact]
    public void A_new_change_to_the_build_empties_the_redo()
    {
        var driver = new LoopDriver();
        driver.Send(id => new PlacePart(id, Board, TestParts.Board.Id, null, default));
        driver.Send(PlaceLow(7, "a3"));
        driver.Send(id => new Undo(id));
        driver.Send(PlaceLow(8, "a4"));
        var snapshot = driver.Slice();
        driver.Events();

        Assert.False(snapshot.Undo.CanRedo);
        driver.Send(id => new Redo(id));
        Assert.Equal([Board, 8], driver.Slice().Topology.Parts.Select(part => part.Part.Id));
        Assert.Empty(driver.Events());
    }

    [Fact]
    public void Undo_and_redo_of_placing_removing_and_moving_a_powered_board_keep_its_grade()
    {
        var driver = new LoopDriver();
        var powered = TestParts.PoweredBoard.Id;
        string? GradeOfBoard() => driver.Slice().Topology.Parts.SingleOrDefault(part => part.Part.Id == Board)?.Part.Grade;
        void Step<T>(Func<long, T> command) where T : Command { driver.Send(id => command(id)); driver.Slice(); }

        Step(id => new PlacePart(id, Board, powered, "powered", new WorkbenchPoint(0, 0)));
        Assert.Equal("powered", GradeOfBoard());
        Step(id => new Undo(id));
        Assert.Null(GradeOfBoard());
        Assert.Equal(2, driver.Slice().Career.Copies(powered, "powered"));
        Step(id => new Redo(id));
        Assert.Equal("powered", GradeOfBoard());

        Step(id => new MovePart(id, Board, new WorkbenchPoint(50, 60)));
        Step(id => new Undo(id));
        Assert.Equal("powered", GradeOfBoard());
        Step(id => new Redo(id));
        Assert.Equal("powered", GradeOfBoard());

        Step(id => new RemovePart(id, Board));
        Assert.Null(GradeOfBoard());
        Step(id => new Undo(id));
        Assert.Equal("powered", GradeOfBoard());
        Assert.Equal(1, driver.Slice().Career.Copies(powered, "powered"));
        Step(id => new Redo(id));
        Assert.Null(GradeOfBoard());
        Step(id => new Undo(id));
        Assert.Equal("powered", GradeOfBoard());
    }

    [Fact]
    public void A_refused_command_or_one_that_changes_nothing_takes_no_step_and_keeps_the_redo()
    {
        var driver = new LoopDriver();
        driver.Send(id => new PlacePart(id, Board, TestParts.Board.Id, null, new WorkbenchPoint(10, 20)));
        driver.Send(PlaceLow(7, "a3"));
        driver.Send(id => new Undo(id));
        var before = driver.Slice().Undo;

        driver.Send(id => new PlacePart(id, 9, TestParts.Inverter.Id, null, default, [new(1, Board, "a1"), new(2, Board, "a1")]));
        driver.Send(id => new RemovePart(id, 99));
        driver.Send(id => new MovePart(id, Board, new WorkbenchPoint(10, 20)));
        var after = driver.Slice();

        Assert.Equal(2, driver.Events().OfType<Rejected>().Count());
        Assert.Same(before, after.Undo);
        driver.Send(id => new Redo(id));
        Assert.Equal([Board, 7], driver.Slice().Topology.Parts.Select(part => part.Part.Id));
    }

    [Fact]
    public void Operating_a_control_buying_and_the_editor_are_no_steps_and_keep_the_redo()
    {
        var shop = new TechData(
            "test.shop", "test.tech.shop", [], successConditions: [new SuccessCondition("test.shop.validation", "work-units-per-second", 0)],
            unlockedParts: [new UnlockedPart(TestParts.Lever.Id, "pro")], source: "shop.json");
        var follower = TestTechs.Follower(shop);
        var driver = new LoopDriver(techs: TestTechs.Tree(shop, follower));
        driver.Career.RestoreUnlocked(follower.Id);
        driver.Send(PlaceKnob());
        driver.Send(id => new PlacePart(id, 6, TestParts.Low.Id, null, default));
        driver.Send(id => new Undo(id));
        var before = driver.Slice();
        Assert.True(before.Undo.CanUndo);
        Assert.True(before.Undo.CanRedo);

        driver.Send(id => new SetControl(id, Knob, "mode", 2));
        driver.Send(id => new Buy(id, TestParts.Lever.Id, "pro", 1));
        driver.Send(id => new WriteEditorBytes(id, 0, ImmutableArray.Create<byte>(1, 2, 3)));
        driver.Send(id => new FillEditorImage(id, 0xEA));
        driver.Send(id => new SetEditorSource(id, "lda #1"));
        var after = driver.Slice();

        Assert.Empty(driver.Events().OfType<Rejected>());
        Assert.Same(before.Undo, after.Undo);
        driver.Send(id => new Redo(id));
        Assert.Equal([Knob, 6], driver.Slice().Topology.Parts.Select(part => part.Part.Id));
    }

    [Fact]
    public void An_undo_gives_back_no_money_and_leaves_unlocked_techs_and_records_as_they_are()
    {
        var career = TestParts.Career();
        var record = new RecordId("test.count", "work-units-per-second");
        career.MeetCondition(TestTechs.Validated, TestTechs.Validated.SuccessConditions[0], [new("work-units-per-second", 12.5)]);
        var driver = new LoopDriver(career, techs: TestTechs.Tree(TestTechs.Validated, TestTechs.HighAndLow));
        driver.Send(id => new PlacePart(id, Board, TestParts.Board.Id, null, default));
        driver.Send(PlaceLow(7, "a3"));
        driver.Send(id => new PlacePart(id, 8, TestParts.High.Id, null, default, [new(1, Board, "a4"), new(2, Board, "b4")]));
        var placed = driver.Slice().Career;
        Assert.Contains(TestTechs.HighAndLow.Id, placed.UnlockedTechs);
        driver.Events();

        driver.Send(id => new Undo(id));
        driver.Send(id => new Undo(id));
        var undone = driver.Slice();

        Assert.Equal(placed.Money, undone.Career.Money);
        Assert.Contains(TestTechs.HighAndLow.Id, undone.Career.UnlockedTechs);
        Assert.Equal(12.5, undone.Career.RecordsOf(TestTechs.Validated.Id).Values[record]);
        Assert.Equal(placed.Copies(TestParts.Inverter.Id), undone.Career.Copies(TestParts.Inverter.Id));
        Assert.DoesNotContain(driver.Events(), each => each is TechUnlocked);

        driver.Send(id => new Redo(id));
        driver.Send(id => new Redo(id));
        var redone = driver.Slice();
        Assert.Equal(placed.Money, redone.Career.Money);
        Assert.DoesNotContain(driver.Events(), each => each is TechUnlocked);
    }

    [Fact]
    public void An_undo_or_a_redo_breaks_the_trial_and_recompiles_while_the_build_runs()
    {
        var driver = new LoopDriver(newSeed: () => 1);
        driver.PlaceInverterCircuit();
        driver.Send(id => new SetPower(id, On: true));
        for (var slice = 0; slice < 3; slice++)
            driver.Slice();
        var running = driver.Slice();
        Assert.Equal(NetValue.Strong0, ValueAtPin(running, 3, 2));

        driver.Send(id => new Undo(id));
        var undone = driver.Slice();
        Assert.True(undone.IsPowered);
        Assert.True(undone.TrialsBrokenAt > running.TrialsBrokenAt);
        Assert.DoesNotContain(undone.Topology.Parts, part => part.Part.Id == 3);
        var undoneAt = undone.TrialsBrokenAt;

        for (var slice = 0; slice < 3; slice++)
            driver.Slice();
        driver.Send(id => new Redo(id));
        var redone = driver.Slice();
        Assert.True(redone.TrialsBrokenAt > undoneAt);
        Assert.Equal(NetValue.Strong0, ValueAtPin(driver.Slice(), 3, 2));
    }

    [Fact]
    public void Switching_the_power_leaves_the_steps_as_they_are()
    {
        var driver = new LoopDriver(newSeed: () => 1);
        driver.PlaceInverterCircuit();
        driver.Send(id => new Undo(id));
        driver.Send(id => new SetPower(id, On: true));
        driver.Send(id => new SetPower(id, On: false));
        var snapshot = driver.Slice();

        Assert.True(snapshot.Undo.CanUndo);
        Assert.True(snapshot.Undo.CanRedo);
    }

    [Fact]
    public void A_new_career_starts_with_no_step()
    {
        var driver = LoopDriver.WithoutCareer();
        driver.Send(id => new NewCareer(id));
        driver.Send(PlaceKnob());
        Assert.True(driver.Slice().Undo.CanUndo);

        driver.Send(id => new NewCareer(id));
        var snapshot = driver.Slice();

        Assert.False(snapshot.Undo.CanUndo);
        driver.Send(id => new Undo(id));
        driver.Slice();
        Assert.Empty(driver.Events());
    }

    [Fact]
    public void Steps_are_not_saved_and_an_opened_career_starts_with_none()
    {
        var data = new DataFolder(_folder.Path);
        var driver = LoopDriver.WithoutCareer(data: data);
        driver.Send(id => new NewCareer(id));
        driver.Send(id => new PlacePart(id, Board, TestParts.Board.Id, null, default));
        driver.Send(PlaceLow(7, "a3"));
        driver.Send(PlaceLow(8, "a4"));
        driver.Send(id => new Undo(id));
        Assert.True(driver.Slice().Undo.CanRedo);

        driver.Send(id => new OpenCareer(id, "career-1"));
        var opened = driver.Slice();

        Assert.False(opened.Undo.CanUndo);
        Assert.False(opened.Undo.CanRedo);
        Assert.Equal([Board, 7], opened.Topology.Parts.Select(part => part.Part.Id));
        driver.Send(id => new Undo(id));
        Assert.Equal([Board, 7], driver.Slice().Topology.Parts.Select(part => part.Part.Id));
    }

    [Fact]
    public void An_id_given_before_on_the_workbench_is_refused_for_a_new_part_or_wire()
    {
        var driver = new LoopDriver();
        driver.Send(id => new PlacePart(id, Board, TestParts.Board.Id, null, default));
        driver.Send(PlaceLow(7, "a3"));
        driver.Send(id => new Undo(id));
        driver.Slice();

        var part = driver.Send(PlaceLow(7, "a4"));
        var wire = driver.Send(id => new AddWire(id, 7, TestParts.Wire.Id, null, Hole("b1"), Hole("b2")));
        var snapshot = driver.Slice();

        var refusals = driver.Events().OfType<Rejected>().ToList();
        Assert.Equal([(part, RejectionKeys.IdUsed), (wire, RejectionKeys.IdUsed)], refusals.Select(each => (each.CommandId, each.MessageKey)));
        Assert.Equal(EventArgument.Integer("id", 7), refusals[0].Argument("id"));
        Assert.Equal([Board], snapshot.Topology.Parts.Select(each => each.Part.Id));
        Assert.True(snapshot.Undo.CanRedo);
        driver.Send(id => new Redo(id));
        Assert.Equal([Board, 7], driver.Slice().Topology.Parts.Select(each => each.Part.Id));
    }

    [Theory]
    [InlineData("en")]
    [InlineData("fr")]
    public void Every_kind_of_step_and_the_id_refusal_have_a_text_in_English_and_French(string language)
    {
        var table = System.Text.Json.JsonDocument.Parse(File.ReadAllText(BuildCommandTests.CoreLanguageFile(language)));

        var missing = UndoKeys.All.Append(RejectionKeys.IdUsed).Where(key => !table.RootElement.TryGetProperty(key, out _)).ToList();

        Assert.Empty(missing);
    }

    [Fact]
    public void Every_change_to_the_build_is_a_step_and_a_part_removed_comes_back_with_its_controls()
    {
        var driver = new LoopDriver();
        driver.Send(id => new PlacePart(id, Board, TestParts.Board.Id, null, default));
        driver.Send(PlaceKnob());
        driver.Send(id => new SetControl(id, Knob, "mode", 2));
        driver.Send(id => new AddWire(id, 10, TestParts.Wire.Id, null, Hole("a1"), Hole("b1")));
        driver.Send(id => new BendWire(id, 10, [new WorkbenchPoint(50, 50)]));
        driver.Send(id => new MovePart(id, Knob, new WorkbenchPoint(900, 900)));
        driver.Send(id => new RemoveWire(id, 10));
        driver.Send(id => new RemovePart(id, Knob));
        var built = driver.Slice();
        Assert.Empty(driver.Events());
        Assert.Equal([Board], built.Topology.Parts.Select(part => part.Part.Id));
        Assert.Equal(UndoKeys.RemovePart, built.Undo.NextUndo!.Key);
        var (builtParts, builtInventory) = (built.Topology.Parts, built.Career.Inventory);

        driver.Send(id => new Undo(id));
        var knobBack = driver.Slice();
        var knob = knobBack.Topology.Parts.Single(part => part.Part.Id == Knob);
        Assert.Equal([2], knob.ControlValues);
        Assert.Equal(new WorkbenchPoint(900, 900), knob.Part.Position);
        Assert.Equal(0, knobBack.Career.Copies(TestParts.Knob.Id, "good"));

        driver.Send(id => new Undo(id));
        var wireBack = Assert.Single(driver.Slice().Topology.Wires).Wire;
        Assert.Equal([new WorkbenchPoint(50, 50)], wireBack.Bends);

        driver.Send(id => new Undo(id));
        driver.Send(id => new Undo(id));
        var undone = driver.Slice();
        Assert.Equal(new WorkbenchPoint(300, 400), undone.Topology.Parts.Single(part => part.Part.Id == Knob).Part.Position);
        Assert.Empty(Assert.Single(undone.Topology.Wires).Wire.Bends);

        driver.Send(id => new Undo(id));
        driver.Send(id => new Undo(id));
        var bare = driver.Slice();
        Assert.Equal([Board], bare.Topology.Parts.Select(part => part.Part.Id));
        Assert.Empty(bare.Topology.Wires);
        Assert.Equal(1, bare.Career.Copies(TestParts.Knob.Id, "good"));
        Assert.Equal(10, bare.Career.Copies(TestParts.Wire.Id));

        for (var step = 0; step < 6; step++)
            driver.Send(id => new Redo(id));
        var redone = driver.Slice();
        Assert.Equal(builtParts.Select(part => part.Part), redone.Topology.Parts.Select(part => part.Part));
        Assert.Empty(redone.Topology.Wires);
        Assert.Equal(builtInventory, redone.Career.Inventory);
        Assert.Empty(driver.Events().OfType<Rejected>());
    }
}
