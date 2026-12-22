using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Simulation;
using static RetroComputer.Game.Tests.LoopDriver;

namespace RetroComputer.Game.Tests;

/// <summary>
/// <see cref="MovePart"/>: a part placed on the workbench moved somewhere else, applied whole or refused with the build
/// untouched; what it carries and the wires that follow it move with it.
/// </summary>
public sealed class MovePartTests : IDisposable
{
    private const int Other = 2, Moved = 3, Knob = 4, WireId = 5, SecondWire = 6, SecondBoard = 7, Programmer = 8, Meter = 9;

    private readonly TemporaryFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void A_part_moved_keeps_its_id_grade_controls_content_and_wires()
    {
        var driver = new LoopDriver();
        driver.Career.Inventory.Add(TestParts.Memory.Id);
        driver.Send(id => new PlacePart(id, Board, TestParts.Board.Id, null, default));
        driver.Send(id => new PlacePart(id, Knob, TestParts.Knob.Id, "good", new WorkbenchPoint(2000, 0)));
        driver.Send(id => new SetControl(id, Knob, "mode", 2));
        driver.Send(id => new AddWire(id, WireId, TestParts.Wire.Id, null, CircuitPoint.AtPin(Knob, 1), Hole("a1"), [new WorkbenchPoint(1000, 500, true)]));
        driver.Send(id => new PlacePart(id, Moved, TestParts.Memory.Id, null, default, [new(1, Board, "a2"), new(2, Board, "b2")]));
        driver.Slice();
        driver.Career.MainWorkbench.Build.SetContent(Moved, [1, 2, 3, 4]);
        var inventory = driver.Career.Inventory.Count(TestParts.Knob.Id);

        driver.Send(id => new MovePart(id, Knob, new WorkbenchPoint(3000, 700)));
        driver.Send(id => new MovePart(id, Moved, new WorkbenchPoint(200, 0), [new(1, Board, "a3"), new(2, Board, "b3")]));
        var snapshot = driver.Slice();

        Assert.Empty(driver.Events());
        var build = driver.Career.MainWorkbench.Build;
        Assert.True(build.TryGetPart(Knob, out var knob));
        Assert.Equal(new PlacedPart(Knob, TestParts.Knob.Id, "good", new WorkbenchPoint(3000, 700), []), knob with { PlantedPins = [] });
        Assert.Equal(2, build.ControlValue(Knob, "mode"));
        Assert.True(build.TryGetWire(WireId, out var wire));
        Assert.Equal((CircuitPoint.AtPin(Knob, 1), Hole("a1")), (wire.From.First, wire.To.First));
        Assert.Equal([new WorkbenchPoint(1000, 500, true)], wire.Bends);
        Assert.Equal([1, 2, 3, 4], build.Content(Moved).ToArray());
        Assert.Equal(inventory, driver.Career.Inventory.Count(TestParts.Knob.Id));
        Assert.True(build.IsFree(Board, "a2"));
        Assert.False(build.IsFree(Board, "a3"));
        Assert.Equal(new WorkbenchPoint(200, 0), snapshot.Topology.Parts.Single(part => part.Part.Id == Moved).Part.Position);
    }

    [Fact]
    public void A_hole_taken_by_another_part_refuses_the_move_and_the_build_stays_as_it_was()
    {
        var driver = new LoopDriver();
        driver.Send(id => new PlacePart(id, Board, TestParts.Board.Id, null, default));
        driver.Send(id => new PlacePart(id, Other, TestParts.High.Id, null, default, [new(1, Board, "a4"), new(2, Board, "b4")]));
        driver.Send(id => new PlacePart(id, Moved, TestParts.Inverter.Id, null, default, [new(1, Board, "a1"), new(2, Board, "a2")]));
        var before = driver.Slice();

        var refused = driver.Send(id => new MovePart(id, Moved, new WorkbenchPoint(200, 0), [new(1, Board, "a3"), new(2, Board, "a4")]));
        var after = driver.Slice();

        var rejected = Assert.Single(driver.Events().OfType<Rejected>());
        Assert.Equal((refused, RejectionKeys.HoleOccupied), (rejected.CommandId, rejected.MessageKey));
        Assert.Equal(before.Topology.Version, after.Topology.Version);
        Assert.True(driver.Career.MainWorkbench.Build.TryGetPart(Moved, out var part));
        Assert.Equal([new PlantedPin(1, Board, "a1"), new PlantedPin(2, Board, "a2")], part.PlantedPins);
        Assert.True(driver.Career.MainWorkbench.Build.IsFree(Board, "a3"));
    }

    [Fact]
    public void A_part_moves_one_hole_over_its_own_old_holes()
    {
        var driver = new LoopDriver();
        driver.Send(id => new PlacePart(id, Board, TestParts.Board.Id, null, default));
        driver.Send(id => new PlacePart(id, Moved, TestParts.Inverter.Id, null, default, [new(1, Board, "a1"), new(2, Board, "a2")]));
        driver.Slice();

        driver.Send(id => new MovePart(id, Moved, new WorkbenchPoint(100, 0), [new(1, Board, "a2"), new(2, Board, "a3")]));
        driver.Slice();

        Assert.Empty(driver.Events());
        var build = driver.Career.MainWorkbench.Build;
        Assert.True(build.TryGetPart(Moved, out var part));
        Assert.Equal([new PlantedPin(1, Board, "a2"), new PlantedPin(2, Board, "a3")], part.PlantedPins);
        Assert.True(build.IsFree(Board, "a1"));
        Assert.False(build.IsFree(Board, "a2"));
    }

    [Fact]
    public void A_breadboard_moved_keeps_its_nets_carries_its_parts_and_shifts_only_the_wires_that_move_whole()
    {
        var driver = TwoBoards();
        driver.Send(id => new PlacePart(id, Other, TestParts.High.Id, null, new WorkbenchPoint(0, 0), [new(1, Board, "a1"), new(2, Board, "c1")]));
        driver.Send(id => new AddWire(id, WireId, TestParts.Wire.Id, null, Hole("a2"), Hole("b2"), [new WorkbenchPoint(50, 50)]));
        driver.Send(id => new AddWire(id, SecondWire, TestParts.Wire.Id, null, Hole("a3"), CircuitPoint.AtHole(SecondBoard, "b1"), [new WorkbenchPoint(500, 0)]));
        var before = driver.Slice();

        driver.Send(id => new MovePart(id, Board, new WorkbenchPoint(0, 1000)));
        var after = driver.Slice();

        Assert.Empty(driver.Events());
        var build = driver.Career.MainWorkbench.Build;
        Assert.True(build.TryGetPart(Board, out var board));
        Assert.Equal(new WorkbenchPoint(0, 1000), board.Position);
        Assert.True(build.TryGetPart(Other, out var high));
        Assert.Equal(new WorkbenchPoint(0, 1000), high.Position);
        Assert.Equal([new PlantedPin(1, Board, "a1"), new PlantedPin(2, Board, "c1")], high.PlantedPins);
        Assert.True(build.TryGetWire(WireId, out var whole));
        Assert.Equal([new WorkbenchPoint(50, 1050)], whole.Bends);
        Assert.True(build.TryGetWire(SecondWire, out var half));
        Assert.Equal([new WorkbenchPoint(500, 0)], half.Bends);
        Assert.Equal(NetsOf(before), NetsOf(after));
    }

    [Fact]
    public void A_resistor_straddling_two_boards_stretches_within_its_span_and_beyond_it_the_move_is_refused()
    {
        var driver = TwoBoards();
        driver.Send(id => new MovePart(id, SecondBoard, new WorkbenchPoint(400, 0)));
        driver.Send(id => new PlacePart(id, Moved, TestParts.Resistor.Id, null, new WorkbenchPoint(400, 0),
            [new(1, SecondBoard, "a1"), new(2, Board, "a4")]));
        driver.Slice();
        Assert.Empty(driver.Events());

        driver.Send(id => new MovePart(id, SecondBoard, new WorkbenchPoint(350, 0)));
        driver.Slice();

        Assert.Empty(driver.Events());
        var build = driver.Career.MainWorkbench.Build;
        Assert.True(build.TryGetPart(Moved, out var resistor));
        Assert.Equal(new WorkbenchPoint(350, 0), resistor.Position);
        Assert.Equal([new PlantedPin(1, SecondBoard, "a1"), new PlantedPin(2, Board, "a4")], resistor.PlantedPins);

        var refused = driver.Send(id => new MovePart(id, SecondBoard, new WorkbenchPoint(1000, 0)));
        driver.Slice();

        var rejected = Assert.Single(driver.Events().OfType<Rejected>());
        Assert.Equal((refused, RejectionKeys.LeadsTooFar), (rejected.CommandId, rejected.MessageKey));
        Assert.True(build.TryGetPart(SecondBoard, out var board));
        Assert.Equal(new WorkbenchPoint(350, 0), board.Position);
        Assert.True(build.TryGetPart(Moved, out resistor));
        Assert.Equal(new WorkbenchPoint(350, 0), resistor.Position);
    }

    [Fact]
    public void A_dip_straddling_two_boards_refuses_the_move_naming_it()
    {
        var driver = TwoBoards();
        driver.Send(id => new PlacePart(id, Moved, TestParts.Inverter.Id, null, default, [new(1, Board, "a1"), new(2, SecondBoard, "a1")]));
        driver.Slice();

        var refused = driver.Send(id => new MovePart(id, SecondBoard, new WorkbenchPoint(1000, 500)));
        driver.Slice();

        var rejected = Assert.Single(driver.Events().OfType<Rejected>());
        Assert.Equal((refused, RejectionKeys.PartStraddles), (rejected.CommandId, rejected.MessageKey));
        Assert.Equal(EventArgument.Key("part", TestParts.Inverter.NameKey), rejected.Argument("part"));
        Assert.True(driver.Career.MainWorkbench.Build.TryGetPart(SecondBoard, out var board));
        Assert.Equal(new WorkbenchPoint(1000, 0), board.Position);
    }

    [Fact]
    public void A_programmer_moved_carries_its_chip_and_a_chip_moved_out_of_the_socket_is_planted_or_loose()
    {
        var driver = new LoopDriver();
        driver.Career.Inventory.Add(TestParts.Memory.Id);
        driver.Career.Inventory.Add(TestParts.Programmer.Id);
        driver.Send(id => new PlacePart(id, Board, TestParts.Board.Id, null, default));
        driver.Send(id => new PlacePart(id, Programmer, TestParts.Programmer.Id, null, new WorkbenchPoint(1000, 2000)));
        driver.Send(id => new PlacePart(id, Moved, TestParts.Memory.Id, null, default, [new(1, Board, "a1"), new(2, Board, "c1")]));
        driver.Send(id => new MoveChipToProgrammer(id, Moved, Programmer));
        driver.Slice();

        driver.Send(id => new MovePart(id, Programmer, new WorkbenchPoint(1500, 2500)));
        driver.Slice();

        Assert.Empty(driver.Events());
        var build = driver.Career.MainWorkbench.Build;
        Assert.True(build.TryGetPart(Moved, out var chip));
        Assert.Equal((new WorkbenchPoint(1600, 2800), Programmer), (chip.Position, chip.Socket));

        driver.Send(id => new MovePart(id, Moved, new WorkbenchPoint(3000, 0)));
        driver.Slice();

        Assert.Empty(driver.Events());
        Assert.True(build.TryGetPart(Moved, out chip));
        Assert.Equal((new WorkbenchPoint(3000, 0), (int?)null), (chip.Position, chip.Socket));
        Assert.Empty(chip.PlantedPins);

        driver.Send(id => new MoveChipToProgrammer(id, Moved, Programmer));
        driver.Send(id => new MovePart(id, Moved, default, [new(1, Board, "a2"), new(2, Board, "b2")]));
        var planted = driver.Slice();

        Assert.Empty(driver.Events());
        Assert.True(build.TryGetPart(Moved, out chip));
        Assert.Null(chip.Socket);
        Assert.Equal([new PlantedPin(1, Board, "a2"), new PlantedPin(2, Board, "b2")], chip.PlantedPins);
        Assert.All(planted.Topology.Parts.Single(part => part.Part.Id == Moved).NetOfPin, net => Assert.True(net >= 0));
    }

    [Fact]
    public void A_move_while_switched_on_recompiles_and_the_chips_keep_their_state()
    {
        var driver = new LoopDriver();
        driver.Career.Inventory.Add(TestParts.Meter.Id);
        driver.Send(id => new PlacePart(id, Meter, TestParts.Meter.Id, null, new WorkbenchPoint(1000, 0)));
        driver.Send(id => new SetPower(id, On: true));
        driver.Slice();
        var before = driver.Slice();
        driver.Events();
        var ticks = before.Readings[1];
        Assert.True(ticks > 0);

        driver.Send(id => new MovePart(id, Meter, new WorkbenchPoint(2000, 0)));
        var after = driver.Slice();

        Assert.Empty(driver.Events());
        Assert.True(after.Topology.Version > before.Topology.Version);
        Assert.True(after.IsRunning);
        Assert.True(after.Readings[1] > ticks);
    }

    [Fact]
    public void An_unknown_part_is_refused()
    {
        var driver = new LoopDriver();

        var refused = driver.Send(id => new MovePart(id, 42, default));
        driver.Slice();

        var rejected = Assert.Single(driver.Events().OfType<Rejected>());
        Assert.Equal((refused, RejectionKeys.NoSuchPart), (rejected.CommandId, rejected.MessageKey));
    }

    [Fact]
    public void The_new_position_and_the_shifted_bends_survive_a_save_and_a_load()
    {
        var data = new DataFolder(_folder.Path);
        var driver = TwoBoards();
        driver.Send(id => new AddWire(id, WireId, TestParts.Wire.Id, null, Hole("a2"), Hole("b2"), [new WorkbenchPoint(50, 50)]));
        driver.Send(id => new MovePart(id, Board, new WorkbenchPoint(100, 1000)));
        driver.Slice();
        Assert.Empty(driver.Events());

        data.SaveCareer("career-1", driver.Career, TestParts.Registry(), DateTimeOffset.UnixEpoch);
        var loaded = data.LoadCareer("career-1", TestParts.Registry()).MainWorkbench.Build;

        Assert.True(loaded.TryGetPart(Board, out var board));
        Assert.Equal(new WorkbenchPoint(100, 1000), board.Position);
        Assert.True(loaded.TryGetWire(WireId, out var wire));
        Assert.Equal([new WorkbenchPoint(150, 1050)], wire.Bends);
    }

    /// <summary>The board at the origin and a second one at (1000, 0).</summary>
    private static LoopDriver TwoBoards()
    {
        var driver = new LoopDriver();
        driver.Send(id => new PlacePart(id, Board, TestParts.Board.Id, null, default));
        driver.Send(id => new PlacePart(id, SecondBoard, TestParts.Board.Id, null, new WorkbenchPoint(1000, 0)));
        driver.Slice();
        Assert.Empty(driver.Events());
        return driver;
    }

    /// <summary>Which pins and wires share a net, as sets of their names: the same however the nets are numbered.</summary>
    private static HashSet<string> NetsOf(Snapshot snapshot)
    {
        var members = new Dictionary<int, SortedSet<string>>();
        foreach (var part in snapshot.Topology.Parts)
        {
            for (var pin = 0; pin < part.NetOfPin.Length; pin++)
                Member(part.NetOfPin[pin], $"{part.Part.Id}.{pin + 1}");
        }
        foreach (var wire in snapshot.Topology.Wires)
            Member(wire.Net, $"wire {wire.Wire.Id}");
        return [.. members.Values.Select(names => string.Join(",", names))];

        void Member(int net, string name)
        {
            if (net < 0) return;
            if (!members.TryGetValue(net, out var names))
                members[net] = names = [];
            names.Add(name);
        }
    }
}
