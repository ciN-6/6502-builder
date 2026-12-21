using System.Text.Json.Nodes;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Simulation;
using static RetroComputer.Game.Tests.LoopDriver;

namespace RetroComputer.Game.Tests;

/// <summary>The Orientation of a part placed: given by <see cref="PlacePart"/> and <see cref="MovePart"/>, saved, and turning its holes and socket.</summary>
public sealed class OrientationTests : IDisposable
{
    private const int Moved = 3, Knob = 4, WireId = 5, SecondBoard = 7, Programmer = 8, Chip = 9;

    private readonly TemporaryFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void The_rotation_helper_turns_a_quarter_clockwise_on_screen_and_four_quarters_come_back()
    {
        Assert.Equal((0.0, 100.0), Orientation.Quarter.Rotate(100, 0));
        Assert.Equal((-100.0, 0.0), Orientation.Half.Rotate(100, 0));
        Assert.Equal((0.0, -100.0), Orientation.ThreeQuarters.Rotate(100, 0));
        Assert.Equal(Orientation.None, Orientation.ThreeQuarters.Turned(1));
        Assert.Equal(Orientation.ThreeQuarters, Orientation.None.Turned(-1));
        foreach (var orientation in Orientations.All)
            Assert.Equal((30.0, -70.0), orientation.Unrotate(orientation.Rotate(30, -70).X, orientation.Rotate(30, -70).Y));
    }

    [Fact]
    public void A_rotation_changes_the_orientation_and_keeps_the_id_grade_controls_and_wires()
    {
        var driver = new LoopDriver();
        driver.Send(id => new PlacePart(id, Knob, TestParts.Knob.Id, "good", new WorkbenchPoint(2000, 0)));
        driver.Send(id => new PlacePart(id, Moved, TestParts.Low.Id, null, new WorkbenchPoint(3000, 0)));
        driver.Send(id => new SetControl(id, Knob, "mode", 1));
        driver.Send(id => new AddWire(id, WireId, TestParts.Wire.Id, null, CircuitPoint.AtPin(Knob, 1), CircuitPoint.AtPin(Moved, 1), [new WorkbenchPoint(2500, 500)]));
        driver.Slice();

        driver.Send(id => new MovePart(id, Knob, new WorkbenchPoint(2100, 0), Orientation: Orientation.Quarter));
        var snapshot = driver.Slice();

        Assert.Empty(driver.Events());
        var knob = snapshot.Topology.Parts.Single(part => part.Part.Id == Knob).Part;
        Assert.Equal(new PlacedPart(Knob, TestParts.Knob.Id, "good", new WorkbenchPoint(2100, 0), [], Orientation: Orientation.Quarter), knob with { PlantedPins = [] });
        var build = driver.Career.MainWorkbench.Build;
        Assert.Equal(1, build.ControlValue(Knob, "mode"));
        Assert.True(build.TryGetWire(WireId, out var wire));
        Assert.Equal((CircuitPoint.AtPin(Knob, 1), CircuitPoint.AtPin(Moved, 1)), (wire.From.First, wire.To.First));
        Assert.Equal([new WorkbenchPoint(2500, 500)], wire.Bends);
    }

    [Fact]
    public void A_rotation_where_placing_would_be_refused_is_refused_and_the_part_stays_as_it_was()
    {
        var driver = new LoopDriver();
        driver.Send(id => new PlacePart(id, Board, TestParts.Board.Id, null, default));
        driver.Send(id => new PlacePart(id, 2, TestParts.High.Id, null, default, [new(1, Board, "a1"), new(2, Board, "c1")]));
        driver.Send(id => new PlacePart(id, Moved, TestParts.Inverter.Id, null, new WorkbenchPoint(0, 100), [new(1, Board, "b1"), new(2, Board, "b2")]));
        driver.Slice();

        var refused = driver.Send(id => new MovePart(id, Moved, new WorkbenchPoint(0, 100), [new(1, Board, "b1"), new(2, Board, "a1")], Orientation.ThreeQuarters));
        driver.Slice();

        var rejected = Assert.Single(driver.Events().OfType<Rejected>());
        Assert.Equal((refused, RejectionKeys.HoleOccupied), (rejected.CommandId, rejected.MessageKey));
        Assert.True(driver.Career.MainWorkbench.Build.TryGetPart(Moved, out var part));
        Assert.Equal(Orientation.None, part.Orientation);
        Assert.Equal([new PlantedPin(1, Board, "b1"), new PlantedPin(2, Board, "b2")], part.PlantedPins);
    }

    [Fact]
    public void An_empty_board_turns_and_one_with_a_part_or_a_wire_in_a_hole_is_refused()
    {
        var driver = new LoopDriver();
        driver.Send(id => new PlacePart(id, Board, TestParts.Board.Id, null, default));
        driver.Send(id => new PlacePart(id, SecondBoard, TestParts.Board.Id, null, new WorkbenchPoint(1000, 0)));
        driver.Send(id => new PlacePart(id, Moved, TestParts.Inverter.Id, null, default, [new(1, Board, "a1"), new(2, Board, "b1")]));
        driver.Send(id => new AddWire(id, WireId, TestParts.Wire.Id, null, CircuitPoint.AtHole(SecondBoard, "a1"), CircuitPoint.AtHole(SecondBoard, "b4")));
        driver.Slice();

        var refused = new[]
        {
            driver.Send(id => new MovePart(id, Board, default, Orientation: Orientation.Quarter)),
            driver.Send(id => new MovePart(id, SecondBoard, new WorkbenchPoint(1000, 0), Orientation: Orientation.Quarter)),
        };
        driver.Send(id => new RemoveWire(id, WireId));
        driver.Send(id => new MovePart(id, SecondBoard, new WorkbenchPoint(1000, 0), Orientation: Orientation.Half));
        driver.Slice();

        var rejected = driver.Events().OfType<Rejected>().ToList();
        Assert.Equal(refused, rejected.Select(each => each.CommandId));
        Assert.All(rejected, each => Assert.Equal(RejectionKeys.PartNotFree, each.MessageKey));
        var build = driver.Career.MainWorkbench.Build;
        Assert.True(build.TryGetPart(Board, out var board));
        Assert.Equal(Orientation.None, board.Orientation);
        Assert.True(build.TryGetPart(SecondBoard, out var second));
        Assert.Equal(Orientation.Half, second.Orientation);
    }

    [Fact]
    public void A_programmer_whose_socket_holds_a_chip_does_not_turn_and_a_chip_put_in_takes_its_orientation()
    {
        var driver = new LoopDriver();
        driver.Career.Inventory.Add(TestParts.Memory.Id);
        driver.Career.Inventory.Add(TestParts.Programmer.Id);
        driver.Send(id => new PlacePart(id, Programmer, TestParts.Programmer.Id, null, new WorkbenchPoint(1000, 2000), Orientation: Orientation.Half));
        driver.Send(id => new PlacePart(id, Chip, TestParts.Memory.Id, null, new WorkbenchPoint(3000, 0)));
        driver.Send(id => new MoveChipToProgrammer(id, Chip, Programmer));
        var refused = driver.Send(id => new MovePart(id, Programmer, new WorkbenchPoint(1000, 2000), Orientation: Orientation.None));
        driver.Slice();

        var rejected = Assert.Single(driver.Events().OfType<Rejected>());
        Assert.Equal((refused, RejectionKeys.PartNotFree), (rejected.CommandId, rejected.MessageKey));
        Assert.True(driver.Career.MainWorkbench.Build.TryGetPart(Chip, out var chip));
        Assert.Equal((new WorkbenchPoint(1000 - 100, 2000 - 300), Orientation.Half), (chip.Position, chip.Orientation));
    }

    [Fact]
    public void Holes_of_a_turned_board_lie_where_it_turns_them_and_its_strips_still_join_their_pins()
    {
        var driver = new LoopDriver();
        driver.Send(id => new PlacePart(id, Board, TestParts.Board.Id, null, default, Orientation: Orientation.Quarter));
        driver.Send(id => new PlacePart(id, SecondBoard, TestParts.Board.Id, null, new WorkbenchPoint(-200, 0)));
        driver.Send(id => new PlacePart(id, 2, TestParts.High.Id, null, default, [new(1, Board, "a1"), new(2, Board, "c1")]));
        driver.Send(id => new PlacePart(id, Moved, TestParts.Inverter.Id, null, default, [new(1, Board, "a2"), new(2, Board, "b2")]));
        // Turned a quarter, b1 is at (−100, 0): one pin pitch from the second board's a1, at (−200, 0).
        driver.Send(id => new PlacePart(id, Knob, TestParts.Resistor.Id, null, default, [new(1, Board, "b1"), new(2, SecondBoard, "a1")]));
        driver.Send(id => new PlacePart(id, 10, TestParts.Resistor.Id, null, default, [new(1, Board, "b4"), new(2, SecondBoard, "a2")]));
        driver.Send(id => new SetPower(id, On: true));
        driver.Slice();
        var running = driver.Slice();

        var rejected = Assert.Single(driver.Events().OfType<Rejected>());
        Assert.Equal(RejectionKeys.LeadsTooFar, rejected.MessageKey);
        Assert.Equal(NetValue.Strong0, ValueAtPin(running, Moved, 2));
    }

    [Fact]
    public void The_orientation_survives_a_save_and_a_load_and_none_is_not_written()
    {
        var data = new DataFolder(_folder.Path);
        var driver = new LoopDriver();
        driver.Send(id => new PlacePart(id, Board, TestParts.Board.Id, null, default));
        driver.Send(id => new PlacePart(id, Moved, TestParts.Low.Id, null, new WorkbenchPoint(1000, 0), Orientation: Orientation.ThreeQuarters));
        driver.Slice();

        data.SaveCareer("career-1", driver.Career, TestParts.Registry(), DateTimeOffset.UnixEpoch);
        var loaded = data.LoadCareer("career-1", TestParts.Registry()).MainWorkbench.Build;

        Assert.True(loaded.TryGetPart(Moved, out var part));
        Assert.Equal(Orientation.ThreeQuarters, part.Orientation);
        Assert.True(loaded.TryGetPart(Board, out var board));
        Assert.Equal(Orientation.None, board.Orientation);
        var parts = JsonNode.Parse(File.ReadAllText(data.WorkbenchFile("career-1", "main")))!["parts"]!.AsArray();
        Assert.Equal(270, (int)parts.Single(each => (int)each!["id"]! == Moved)!["orientation"]!);
        Assert.Null(parts.Single(each => (int)each!["id"]! == Board)!["orientation"]);
    }

    [Fact]
    public void A_saved_orientation_that_is_not_a_quarter_turn_refuses_the_career_as_unreadable()
    {
        var data = new DataFolder(_folder.Path);
        var driver = new LoopDriver();
        driver.Send(id => new PlacePart(id, Moved, TestParts.Low.Id, null, new WorkbenchPoint(1000, 0)));
        driver.Slice();
        data.SaveCareer("career-1", driver.Career, TestParts.Registry(), DateTimeOffset.UnixEpoch);
        var path = data.WorkbenchFile("career-1", "main");
        var workbench = JsonNode.Parse(File.ReadAllText(path))!;
        workbench["parts"]!.AsArray().Single(each => (int)each!["id"]! == Moved)!["orientation"] = 45;
        File.WriteAllText(path, workbench.ToJsonString());
        File.Delete(path + ".bak");

        var refused = Assert.Throws<SaveRefusedException>(() => data.LoadCareer("career-1", TestParts.Registry()));

        Assert.Equal(RejectionKeys.SaveUnreadable, refused.MessageKey);
    }
}
