using System.Text.Json.Nodes;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Simulation;
using static RetroComputer.Game.Tests.LoopDriver;

namespace RetroComputer.Game.Tests;

/// <summary>
/// The programmer: a programmable chip moved from the build into its socket, out of the circuit, written from the
/// Editor's image or read into it, and moved back with its bytes.
/// </summary>
public sealed class ProgrammerTests : IDisposable
{
    private const int Programmer = 20, Chip = 21, Other = 22;

    private readonly TemporaryFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void A_chip_moved_into_the_socket_leaves_the_circuit_and_its_holes_and_keeps_its_bytes()
    {
        var driver = Driver();
        driver.Career.MainWorkbench.Build.SetContent(Chip, [0x01, 0x02, 0x03, 0x04]);
        var before = driver.Slice();

        driver.Send(id => new MoveChipToProgrammer(id, Chip, Programmer));
        var snapshot = driver.Slice();

        Assert.Empty(driver.Events());
        var chip = snapshot.Topology.Parts.Single(part => part.Part.Id == Chip);
        Assert.Equal(Programmer, chip.Part.Socket);
        Assert.Empty(chip.Part.PlantedPins);
        Assert.Equal(new WorkbenchPoint(1000 + 100, 2000 + 300), chip.Part.Position);
        Assert.All(chip.NetOfPin, net => Assert.Equal(-1, net));
        Assert.True(snapshot.Topology.Version > before.Topology.Version);
        var build = driver.Career.MainWorkbench.Build;
        Assert.True(build.IsFree(Board, "a1"));
        Assert.True(build.IsFree(Board, "c1"));
        Assert.Equal([0x01, 0x02, 0x03, 0x04], build.Content(Chip).ToArray());
        Assert.True(build.TryGetSocketed(Programmer, out var held));
        Assert.Equal(Chip, held.Id);
    }

    [Fact]
    public void Written_from_the_Editor_read_back_into_it_and_moved_back_the_chip_drives_from_its_new_bytes()
    {
        var driver = Driver();
        driver.Send(id => new MoveChipToProgrammer(id, Chip, Programmer));
        driver.Send(id => new FillEditorImage(id, 0xEA));
        driver.Send(id => new WriteEditorBytes(id, 0, [0x00, 0x80]));
        driver.Send(id => new WriteChipFromEditor(id, Programmer));
        driver.Send(id => new FillEditorImage(id, 0x11));
        driver.Send(id => new ReadChipToEditor(id, Programmer));
        var read = driver.Slice();

        Assert.Empty(driver.Events());
        Assert.Equal([0x00, 0x80, 0xEA, 0xEA, 0x11], read.Career.Editor[..5]);
        Assert.Equal([0x00, 0x80, 0xEA, 0xEA], driver.Career.MainWorkbench.Build.Content(Chip).ToArray());

        driver.Send(id => new MovePart(id, Chip, default, [new(1, Board, "a1"), new(2, Board, "c1")]));
        driver.Send(id => new SetPower(id, On: true));
        driver.Slice();
        var running = driver.Slice();

        Assert.Empty(driver.Events().OfType<Rejected>());
        var chip = running.Topology.Parts.Single(part => part.Part.Id == Chip);
        Assert.Null(chip.Part.Socket);
        Assert.Equal(NetValue.Strong0, running.NetValues[chip.NetOfPin[0]]);
    }

    [Fact]
    public void Reading_an_erased_chip_gives_the_Editor_its_erased_bytes()
    {
        var driver = Driver();
        driver.Send(id => new FillEditorImage(id, 0x00));
        driver.Send(id => new MoveChipToProgrammer(id, Chip, Programmer));
        driver.Send(id => new ReadChipToEditor(id, Programmer));
        var snapshot = driver.Slice();

        Assert.Empty(driver.Events());
        Assert.Equal([0xFF, 0xFF, 0xFF, 0xFF, 0x00], snapshot.Career.Editor[..5]);
    }

    [Fact]
    public void Reading_or_writing_an_empty_socket_is_refused()
    {
        var driver = Driver();

        var refused = new[]
        {
            driver.Send(id => new ReadChipToEditor(id, Programmer)),
            driver.Send(id => new WriteChipFromEditor(id, Programmer)),
        };
        driver.Slice();

        var rejected = driver.Events().OfType<Rejected>().ToList();
        Assert.Equal(refused, rejected.Select(each => each.CommandId));
        Assert.All(rejected, each => Assert.Equal(RejectionKeys.SocketEmpty, each.MessageKey));
    }

    [Fact]
    public void A_second_chip_into_an_occupied_socket_is_refused_and_stays_in_the_build()
    {
        var driver = Driver();
        driver.Send(id => new PlacePart(id, Other, TestParts.Memory.Id, null, default, [new(1, Board, "a3"), new(2, Board, "b3")]));
        driver.Send(id => new MoveChipToProgrammer(id, Chip, Programmer));
        var command = driver.Send(id => new MoveChipToProgrammer(id, Other, Programmer));
        driver.Slice();

        var rejected = Assert.Single(driver.Events().OfType<Rejected>());
        Assert.Equal((command, RejectionKeys.SocketOccupied), (rejected.CommandId, rejected.MessageKey));
        Assert.Equal(EventArgument.Key("part", TestParts.Memory.NameKey), rejected.Argument("part"));
        Assert.True(driver.Career.MainWorkbench.Build.TryGetPart(Other, out var other));
        Assert.Null(other.Socket);
        Assert.False(driver.Career.MainWorkbench.Build.IsFree(Board, "a3"));
    }

    [Fact]
    public void A_chip_with_no_memory_one_too_big_one_wired_and_a_part_with_no_socket_are_refused()
    {
        var driver = Driver();
        driver.Career.Inventory.Add(TestParts.WideMemory.Id);
        driver.Send(id => new PlacePart(id, Other, TestParts.Inverter.Id, null, default, [new(1, Board, "a3"), new(2, Board, "b3")]));
        driver.Send(id => new PlacePart(id, 23, TestParts.WideMemory.Id, null, new WorkbenchPoint(3000, 0)));
        driver.Send(id => new AddWire(id, 24, TestParts.Wire.Id, null, CircuitPoint.AtPin(Chip, 2), Hole("b4")));
        driver.Slice();
        driver.Events();

        var commands = new[]
        {
            driver.Send(id => new MoveChipToProgrammer(id, Other, Programmer)),
            driver.Send(id => new MoveChipToProgrammer(id, 23, Programmer)),
            driver.Send(id => new MoveChipToProgrammer(id, Chip, Programmer)),
            driver.Send(id => new MoveChipToProgrammer(id, Chip, Board)),
        };
        driver.Slice();

        var rejected = driver.Events().OfType<Rejected>().ToList();
        Assert.Equal(commands, rejected.Select(each => each.CommandId));
        Assert.Equal(
            [RejectionKeys.ChipNotProgrammable, RejectionKeys.ChipDoesNotFit, RejectionKeys.PartNotFree, RejectionKeys.NoSocket],
            rejected.Select(each => each.MessageKey));
        Assert.Equal(EventArgument.Key("part", TestParts.Inverter.NameKey), rejected[0].Argument("part"));
        Assert.False(driver.Career.MainWorkbench.Build.TryGetSocketed(Programmer, out _));
    }

    [Fact]
    public void A_chip_from_the_inventory_goes_straight_into_the_socket_with_erased_bytes_and_leaves_the_inventory()
    {
        var driver = Driver();
        var inventory = driver.Career.Inventory.Count(TestParts.Memory.Id);

        driver.Send(id => new PlaceChipInProgrammer(id, Other, TestParts.Memory.Id, null, Programmer));
        driver.Send(id => new MovePart(id, Chip, new WorkbenchPoint(5000, 0)));
        var snapshot = driver.Slice();

        Assert.Empty(driver.Events());
        Assert.Equal(inventory - 1, driver.Career.Inventory.Count(TestParts.Memory.Id));
        var chip = snapshot.Topology.Parts.Single(part => part.Part.Id == Other);
        Assert.Equal(Programmer, chip.Part.Socket);
        Assert.Empty(chip.Part.PlantedPins);
        Assert.Equal(new WorkbenchPoint(1000 + 100, 2000 + 300), chip.Part.Position);
        Assert.All(chip.NetOfPin, net => Assert.Equal(-1, net));
        Assert.True(driver.Career.MainWorkbench.Build.TryGetSocketed(Programmer, out var held));
        Assert.Equal(Other, held.Id);
    }

    [Fact]
    public void A_chip_from_the_inventory_is_refused_like_a_chip_moved_and_nothing_changes()
    {
        var driver = Driver();
        driver.Career.Inventory.Add(TestParts.WideMemory.Id);
        driver.Career.Inventory.Add(TestParts.Inverter.Id);
        driver.Send(id => new PlaceChipInProgrammer(id, Other, TestParts.Memory.Id, null, Programmer));
        driver.Slice();
        driver.Events();
        var inventory = driver.Career.Inventory.Count(TestParts.Memory.Id);
        var inverters = driver.Career.Inventory.Count(TestParts.Inverter.Id);

        var commands = new[]
        {
            driver.Send(id => new PlaceChipInProgrammer(id, 23, TestParts.Inverter.Id, null, Programmer)),
            driver.Send(id => new PlaceChipInProgrammer(id, 24, TestParts.WideMemory.Id, null, Programmer)),
            driver.Send(id => new PlaceChipInProgrammer(id, 25, TestParts.Memory.Id, null, Programmer)),
            driver.Send(id => new PlaceChipInProgrammer(id, 26, TestParts.Memory.Id, null, Board)),
            driver.Send(id => new PlaceChipInProgrammer(id, 27, TestParts.Memory.Id, null, 99)),
            driver.Send(id => new PlaceChipInProgrammer(id, 28, TestParts.Programmer.Id, null, Programmer)),
        };
        driver.Slice();

        var rejected = driver.Events().OfType<Rejected>().ToList();
        Assert.Equal(commands, rejected.Select(each => each.CommandId));
        Assert.Equal(
            [RejectionKeys.ChipNotProgrammable, RejectionKeys.ChipDoesNotFit, RejectionKeys.SocketOccupied, RejectionKeys.NoSocket, RejectionKeys.NoSuchPart, RejectionKeys.ChipNotProgrammable],
            rejected.Select(each => each.MessageKey));
        Assert.Equal(EventArgument.Key("part", TestParts.Memory.NameKey), rejected[2].Argument("part"));
        Assert.Equal(inventory, driver.Career.Inventory.Count(TestParts.Memory.Id));
        Assert.Equal(inverters, driver.Career.Inventory.Count(TestParts.Inverter.Id));
        Assert.True(driver.Career.MainWorkbench.Build.TryGetSocketed(Programmer, out var held));
        Assert.Equal(Other, held.Id);
        Assert.False(driver.Career.MainWorkbench.Build.TryGetPart(23, out _));
    }

    [Fact]
    public void A_chip_not_in_the_inventory_is_refused()
    {
        var driver = Driver();
        while (driver.Career.Inventory.Count(TestParts.Memory.Id) > 0)
            driver.Career.Inventory.TryTake(TestParts.Memory.Id, null);
        var command = driver.Send(id => new PlaceChipInProgrammer(id, 23, TestParts.Memory.Id, null, Programmer));
        driver.Slice();

        var rejected = Assert.Single(driver.Events().OfType<Rejected>());
        Assert.Equal((command, RejectionKeys.NotInInventory), (rejected.CommandId, rejected.MessageKey));
    }

    [Fact]
    public void Taking_the_chip_back_into_occupied_holes_is_refused_and_it_stays_in_the_socket()
    {
        var driver = Driver();
        driver.Send(id => new MoveChipToProgrammer(id, Chip, Programmer));
        driver.Send(id => new PlacePart(id, Other, TestParts.Memory.Id, null, default, [new(1, Board, "a1"), new(2, Board, "c1")]));
        var command = driver.Send(id => new MovePart(id, Chip, default, [new(1, Board, "a1"), new(2, Board, "b1")]));
        driver.Slice();

        var rejected = Assert.Single(driver.Events().OfType<Rejected>());
        Assert.Equal((command, RejectionKeys.HoleOccupied), (rejected.CommandId, rejected.MessageKey));
        Assert.True(driver.Career.MainWorkbench.Build.TryGetSocketed(Programmer, out _));
    }

    [Fact]
    public void The_programmer_holding_a_chip_cannot_be_removed_but_the_chip_can_go_back_to_the_inventory()
    {
        var driver = Driver();
        driver.Send(id => new MoveChipToProgrammer(id, Chip, Programmer));
        var programmer = driver.Send(id => new RemovePart(id, Programmer));
        driver.Send(id => new RemovePart(id, Chip));
        var snapshot = driver.Slice();

        var rejected = Assert.Single(driver.Events().OfType<Rejected>());
        Assert.Equal((programmer, RejectionKeys.PartNotFree), (rejected.CommandId, rejected.MessageKey));
        Assert.Equal(2, snapshot.Career.Copies(TestParts.Memory.Id));
        Assert.False(driver.Career.MainWorkbench.Build.TryGetSocketed(Programmer, out _));
    }

    [Fact]
    public void The_chip_in_the_socket_and_its_bytes_make_the_round_trip_of_the_save()
    {
        var data = new DataFolder(_folder.Path);
        var career = Driver().Career;
        var build = career.MainWorkbench.Build;
        build.TryGetPart(Chip, out var chip);
        build.Move(chip! with { PlantedPins = [], Position = new WorkbenchPoint(1100, 2300), Socket = Programmer });
        build.SetContent(Chip, [0xEA, 0x00, 0x80, 0x42]);

        data.SaveCareer("career-1", career, TestParts.Registry(), DateTimeOffset.UnixEpoch);
        var loaded = data.LoadCareer("career-1", TestParts.Registry()).MainWorkbench.Build;

        Assert.True(loaded.TryGetSocketed(Programmer, out var socketed));
        Assert.Equal(new PlacedPart(Chip, TestParts.Memory.Id, "standard", new WorkbenchPoint(1100, 2300), [], Programmer), socketed with { PlantedPins = [] });
        Assert.Empty(socketed.PlantedPins);
        Assert.Equal([0xEA, 0x00, 0x80, 0x42], loaded.Content(Chip).ToArray());
        var parts = JsonNode.Parse(File.ReadAllText(data.WorkbenchFile("career-1", "main")))!["parts"]!.AsArray();
        Assert.Equal(Programmer, (int)parts.Single(part => (int)part!["id"]! == Chip)!["socket"]!);
    }

    [Theory]
    [InlineData(Board)]
    [InlineData(99)]
    public void A_saved_chip_in_a_part_with_no_socket_refuses_the_career_as_unreadable(int socket)
    {
        var data = new DataFolder(_folder.Path);
        data.SaveCareer("career-1", Driver().Career, TestParts.Registry(), DateTimeOffset.UnixEpoch);
        var path = data.WorkbenchFile("career-1", "main");
        var workbench = JsonNode.Parse(File.ReadAllText(path))!;
        var chip = workbench["parts"]!.AsArray().Single(part => (int)part!["id"]! == Chip)!.AsObject();
        chip.Remove("pins");
        chip["socket"] = socket;
        File.WriteAllText(path, workbench.ToJsonString());
        File.Delete(path + ".bak");

        var refused = Assert.Throws<SaveRefusedException>(() => data.LoadCareer("career-1", TestParts.Registry()));

        Assert.Equal(RejectionKeys.SaveUnreadable, refused.MessageKey);
    }

    [Fact]
    public void A_socket_is_part_of_a_part_s_shape()
    {
        var moved = new PartData(TestParts.Programmer.Id, TestParts.Programmer.NameKey, [], TestParts.Programmer.Package,
            TestParts.Programmer.Price, isEquipment: true, socket: new SocketData(2, DipWidth.Narrow, 200, 300));

        Assert.NotEqual(ShapeFingerprint.Of(TestParts.Programmer), ShapeFingerprint.Of(moved));
    }

    /// <summary>
    /// The board at the origin, the programmer at (1000, 2000) and a memory, erased, planted with OUT in a1 and NC in c1.
    /// </summary>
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
}
