using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Simulation;
using static RetroComputer.Game.Tests.LoopDriver;

namespace RetroComputer.Game.Tests;

/// <summary>Commands that edit the build: the logic thread alone decides, and a refusal changes nothing.</summary>
public sealed class BuildCommandTests
{
    [Fact]
    public void Placing_a_part_takes_a_copy_from_the_inventory_and_shows_it_in_the_topology()
    {
        var driver = new LoopDriver();
        var before = driver.Slice();
        var topologyBefore = before.Topology.Version;
        var careerBefore = before.Career;

        var command = driver.Send(id => new PlacePart(id, Board, TestParts.Board.Id, null, new WorkbenchPoint(1000, 2000)));
        var snapshot = driver.Slice();

        Assert.Equal(command, snapshot.LastCommandId);
        var part = Assert.Single(snapshot.Topology.Parts);
        Assert.Equal(new PlacedPart(Board, TestParts.Board.Id, null, new WorkbenchPoint(1000, 2000), []), part.Part with { PlantedPins = [] });
        Assert.True(snapshot.Topology.Version > topologyBefore);
        Assert.Equal(1, snapshot.Career.Inventory[TestParts.Board.Id]);
        Assert.Equal(2, careerBefore.Inventory[TestParts.Board.Id]);
        Assert.True(snapshot.Career.Version > careerBefore.Version);
        Assert.Empty(driver.Events());
    }

    [Fact]
    public void A_wire_is_a_part_taken_from_the_inventory_and_put_back_when_removed()
    {
        var driver = new LoopDriver();
        driver.Send(id => new PlacePart(id, Board, TestParts.Board.Id, null, default));
        driver.Send(id => new AddWire(id, 10, TestParts.Wire.Id, null, Hole("a1"), Hole("b1"), [new WorkbenchPoint(50, 50)]));
        var placed = driver.Slice();

        var wire = Assert.Single(placed.Topology.Wires);
        Assert.Equal(10, wire.Wire.Id);
        Assert.Equal([new WorkbenchPoint(50, 50)], wire.Wire.Bends);
        Assert.Equal(9, placed.Career.Inventory[TestParts.Wire.Id]);

        driver.Send(id => new RemoveWire(id, 10));
        var removed = driver.Slice();

        Assert.Empty(removed.Topology.Wires);
        Assert.Equal(10, removed.Career.Inventory[TestParts.Wire.Id]);
        Assert.Empty(driver.Events());
    }

    [Fact]
    public void Removing_an_intact_part_puts_it_back_in_the_inventory()
    {
        var driver = new LoopDriver();
        driver.PlaceInverterCircuit();
        driver.Send(id => new RemovePart(id, 3));
        var snapshot = driver.Slice();

        Assert.Equal([Board, 2], snapshot.Topology.Parts.Select(part => part.Part.Id));
        Assert.Equal(2, snapshot.Career.Inventory[TestParts.Inverter.Id]);
        Assert.True(driver.Career.MainWorkbench.Build.IsFree(Board, "a2"));
        Assert.Empty(driver.Events());
    }

    public static TheoryData<string, Func<long, Command>, string> RefusedCommands => new()
    {
        { "part absent from the inventory", id => new PlacePart(id, 20, TestParts.Inverter.Id, null, default, [new(1, Board, "a4"), new(2, Board, "b4")]), RejectionKeys.NotInInventory },
        { "occupied hole", id => new PlacePart(id, 20, TestParts.Low.Id, null, default, [new(1, Board, "a1")]), RejectionKeys.HoleOccupied },
        { "id already taken", id => new PlacePart(id, 3, TestParts.Low.Id, null, default), RejectionKeys.IdTaken },
        { "id taken by a wire", id => new PlacePart(id, 10, TestParts.Low.Id, null, default), RejectionKeys.IdTaken },
        { "unknown part", id => new PlacePart(id, 20, "test.nothing", null, default), RejectionKeys.UnknownPart },
        { "unknown hole", id => new PlacePart(id, 20, TestParts.Low.Id, null, default, [new(1, Board, "z9")]), RejectionKeys.NoSuchHole },
        { "unknown holder", id => new PlacePart(id, 20, TestParts.Low.Id, null, default, [new(1, 99, "a1")]), RejectionKeys.NoSuchPart },
        { "unknown pin", id => new PlacePart(id, 20, TestParts.Low.Id, null, default, [new(2, Board, "a4")]), RejectionKeys.NoSuchPin },
        { "pin planted twice", id => new PlacePart(id, 20, TestParts.Low.Id, null, default, [new(1, Board, "a4"), new(1, Board, "b4")]), RejectionKeys.PinPlantedTwice },
        { "two pins in one hole", id => new PlacePart(id, 20, TestParts.High.Id, null, default, [new(1, Board, "a4"), new(2, Board, "a4")]), RejectionKeys.HoleOccupied },
        { "grade missing", id => new PlacePart(id, 20, TestParts.Knob.Id, null, default), RejectionKeys.GradeNeeded },
        { "unknown grade", id => new PlacePart(id, 20, TestParts.Knob.Id, "gold", default), RejectionKeys.UnknownGrade },
        { "grade of a part without grades", id => new PlacePart(id, 20, TestParts.Low.Id, "cheap", default), RejectionKeys.UnknownGrade },
        { "wire into an occupied hole", id => new AddWire(id, 20, TestParts.Wire.Id, null, Hole("a2"), Hole("b4")), RejectionKeys.HoleOccupied },
        { "wire onto a missing pin", id => new AddWire(id, 20, TestParts.Wire.Id, null, CircuitPoint.AtPin(3, 5), Hole("b4")), RejectionKeys.NoSuchPin },
        { "wire with both ends together", id => new AddWire(id, 20, TestParts.Wire.Id, null, Hole("b4"), Hole("b4")), RejectionKeys.WireEndsTogether },
        { "removing a missing part", id => new RemovePart(id, 99), RejectionKeys.NoSuchPart },
        { "removing a wire as a part", id => new RemovePart(id, 10), RejectionKeys.NoSuchPart },
        { "removing a board that holds parts", id => new RemovePart(id, Board), RejectionKeys.PartNotFree },
        { "removing a missing wire", id => new RemoveWire(id, 3), RejectionKeys.NoSuchWire },
        { "replaying before any power-on", id => new SetPower(id, On: true, ReplaySameSeed: true), RejectionKeys.NoSeedToReplay },
        { "unknown control", id => new SetControl(id, 3, "mode", 1), RejectionKeys.NoSuchControl },
        { "leads planted too far apart", id => new PlacePart(id, 20, TestParts.Resistor.Id, null, default, [new(1, Board, "a4"), new(2, Board, "b3")]), RejectionKeys.LeadsTooFar },
    };

    [Fact]
    public void A_part_with_two_leads_is_planted_from_one_hole_to_another_as_far_apart_as_its_leads_reach()
    {
        var driver = new LoopDriver();
        driver.Send(id => new PlacePart(id, Board, TestParts.Board.Id, null, default));
        driver.Send(id => new PlacePart(id, 20, TestParts.Resistor.Id, null, default, [new(1, Board, "a1"), new(2, Board, "a2")]));
        driver.Send(id => new PlacePart(id, 21, TestParts.Resistor.Id, null, default, [new(1, Board, "a4"), new(2, Board, "b4")]));
        var placed = driver.Slice();

        Assert.Empty(driver.Events());
        Assert.Equal([Board, 20, 21], placed.Topology.Parts.Select(part => part.Part.Id));
        Assert.Equal(placed.Topology.Parts[1].NetOfPin[0], placed.Topology.Parts[1].NetOfPin[1]);
        Assert.NotEqual(placed.Topology.Parts[2].NetOfPin[0], placed.Topology.Parts[2].NetOfPin[1]);
    }

    [Theory]
    [MemberData(nameof(RefusedCommands))]
    public void A_refused_command_comes_back_rejected_with_its_number_and_key_and_changes_nothing(
        string why, Func<long, Command> command, string key)
    {
        // One inverter only, which the circuit uses up.
        var career = TestParts.Career();
        career.Inventory.TryTake(TestParts.Inverter.Id);
        var driver = new LoopDriver(career);
        driver.PlaceInverterCircuit();
        driver.Send(id => new AddWire(id, 10, TestParts.Wire.Id, null, Hole("a3"), Hole("b2")));
        var before = driver.Slice();
        driver.Events();

        var refused = driver.Send(command);
        var after = driver.Slice();

        var rejected = Assert.IsType<Rejected>(Assert.Single(driver.Events()));
        Assert.Equal(refused, rejected.CommandId);
        Assert.True(key == rejected.MessageKey, $"{why}: {rejected.MessageKey}");
        Assert.Equal(refused, after.LastCommandId);
        Assert.Same(before.Topology, after.Topology);
        Assert.Same(before.Career, after.Career);
        Assert.False(after.IsPowered);
    }

    [Fact]
    public void A_refusal_names_what_it_is_about()
    {
        var driver = new LoopDriver();
        driver.PlaceInverterCircuit();
        driver.Send(id => new PlacePart(id, 20, TestParts.Low.Id, null, default, [new(1, Board, "a1")]));
        driver.Send(id => new PlacePart(id, 21, TestParts.Thrower.Id, null, default));
        driver.Send(id => new PlacePart(id, 22, TestParts.Thrower.Id, null, default));
        driver.Slice();

        var events = driver.Events().Cast<Rejected>().ToList();

        Assert.Equal(2, events.Count);
        Assert.Equal(EventArgument.Raw("hole", "a1"), events[0].Argument("hole"));
        Assert.Equal(EventArgument.Key("part", "test.part.thrower"), events[1].Argument("part"));
    }

    [Fact]
    public void A_wire_plugged_onto_a_part_keeps_it_from_being_removed()
    {
        var driver = new LoopDriver();
        driver.Send(id => new PlacePart(id, 5, TestParts.Low.Id, null, default));
        driver.Send(id => new PlacePart(id, Board, TestParts.Board.Id, null, default));
        driver.Send(id => new AddWire(id, 10, TestParts.Wire.Id, null, CircuitPoint.AtPin(5, 1), Hole("a1")));
        var refused = driver.Send(id => new RemovePart(id, 5));
        driver.Send(id => new RemoveWire(id, 10));
        driver.Send(id => new RemovePart(id, 5));
        var snapshot = driver.Slice();

        var rejected = Assert.IsType<Rejected>(Assert.Single(driver.Events()));
        Assert.Equal((refused, RejectionKeys.PartNotFree), (rejected.CommandId, rejected.MessageKey));
        Assert.Equal([Board], snapshot.Topology.Parts.Select(part => part.Part.Id));
    }

    [Fact]
    public void A_control_takes_a_value_it_has_and_the_topology_shows_it()
    {
        var driver = new LoopDriver();
        driver.Send(id => new PlacePart(id, 7, TestParts.Knob.Id, "good", default));
        driver.Send(id => new SetControl(id, 7, "mode", 2));
        var refused = driver.Send(id => new SetControl(id, 7, "mode", 3));
        var snapshot = driver.Slice();

        var part = Assert.Single(snapshot.Topology.Parts);
        Assert.Equal("good", part.Part.Grade);
        Assert.Equal([2], part.ControlValues);
        Assert.Equal(2, driver.Career.MainWorkbench.Build.ControlValue(7, "mode"));
        var rejected = Assert.IsType<Rejected>(Assert.Single(driver.Events()));
        Assert.Equal((refused, RejectionKeys.NoSuchControlValue), (rejected.CommandId, rejected.MessageKey));
    }

    [Fact]
    public void Topology_and_career_summary_are_shared_until_they_change()
    {
        var driver = new LoopDriver();
        driver.PlaceInverterCircuit();
        var first = driver.Slice();
        var topology = first.Topology;
        var career = first.Career;

        var second = driver.Slice();
        Assert.Same(topology, second.Topology);
        Assert.Same(career, second.Career);

        driver.Send(id => new SetPower(id, On: true));
        var powered = driver.Slice();
        Assert.Same(topology, powered.Topology);
        Assert.Same(career, powered.Career);
    }

    [Fact]
    public void Every_rejection_key_has_an_English_text()
    {
        var english = System.Text.Json.JsonDocument.Parse(File.ReadAllText(CoreLanguageFile("en")));

        var missing = RejectionKeys.All.Where(key => !english.RootElement.TryGetProperty(key, out _)).ToList();

        Assert.Empty(missing);
    }

    private static string CoreLanguageFile(string language)
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "RetroComputer.slnx")))
            folder = folder.Parent;
        Assert.NotNull(folder);
        return Path.Combine(folder.FullName, "mods", "core", "lang", $"{language}.json");
    }
}
