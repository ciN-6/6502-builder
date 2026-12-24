using System.Text.Json.Nodes;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Simulation;
using static RetroComputer.Game.Tests.LoopDriver;

namespace RetroComputer.Game.Tests;

/// <summary>
/// What the rules layer makes of a damaged chip: the step it reached is kept with the placed chip (power off, after a
/// recompilation, in the programmer and back, after the career is opened again), told to the view in the topology with no
/// announcement, lost with the chip when it is removed to the inventory, and never repaired by an undo.
/// </summary>
public sealed class DamagedChipRulesTests : IDisposable
{
    private const int High = 2, Low = 5, Chip = 21, Programmer = 20;
    private const long Second = 1_000_000_000;

    private readonly TemporaryFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    /// <summary>A chip (<see cref="TestParts.High"/>, a DIP) driving strip a high against a module driving it low; switched on.</summary>
    private static LoopDriver Shorted(DataFolder? data = null)
    {
        var career = TestParts.Career();
        career.Inventory.Add(TestParts.Memory.Id);
        career.Inventory.Add(TestParts.Programmer.Id);
        var driver = new LoopDriver(career, () => 42, null, data);
        driver.Send(id => new PlacePart(id, Board, TestParts.Board.Id, null, new WorkbenchPoint(0, 0)));
        driver.Send(id => new PlacePart(id, High, TestParts.High.Id, null, default, [new(1, Board, "a1"), new(2, Board, "c1")]));
        driver.Send(id => new PlacePart(id, Low, TestParts.Low.Id, null, default, [new(1, Board, "a2")]));
        driver.Send(id => new SetPower(id, On: true));
        driver.Slice();
        return driver;
    }

    private static Snapshot RunTo(LoopDriver driver, long time)
    {
        Snapshot snapshot;
        do snapshot = driver.Slice();
        while (snapshot.SimulatedTime < time);
        return snapshot;
    }

    private static TopologyPart PartOf(Snapshot snapshot, int placedId) => snapshot.Topology.Parts.Single(part => part.Part.Id == placedId);

    private static Build BuildOf(LoopDriver driver) => driver.Career.MainWorkbench.Build;

    [Fact]
    public void A_chip_whose_heat_reaches_a_step_is_damaged_for_good_with_nothing_announced()
    {
        var driver = Shorted();
        driver.Events();

        var early = RunTo(driver, 2 * Second);
        Assert.Equal(0, PartOf(early, High).DamageStep);
        Assert.False(BuildOf(driver).IsDamaged(High));

        var damaged = RunTo(driver, 3 * Second);
        Assert.Equal(1, PartOf(damaged, High).DamageStep);
        Assert.Equal(1, BuildOf(driver).DamageStep(High));
        Assert.True(BuildOf(driver).IsDamaged(High));
        Assert.False(PartOf(damaged, High).IsBurnt);

        var worse = RunTo(driver, 8 * Second);
        Assert.Equal(3, PartOf(worse, High).DamageStep);

        // Nothing told: no announcement, no burn-out, no rejection.
        Assert.Empty(driver.Events());
        Assert.Equal(0, PartOf(worse, Low).DamageStep);
        Assert.Equal(0, PartOf(worse, Board).DamageStep);
    }

    [Fact]
    public void A_chip_that_burns_out_has_no_step_to_show_since_the_mark_replaces_it_and_the_survivor_keeps_the_third()
    {
        var driver = Shorted();
        var burnt = RunTo(driver, 11 * Second);

        Assert.True(PartOf(burnt, High).IsWholeBurnt);
        Assert.Equal(3, PartOf(burnt, High).DamageStep);
    }

    [Fact]
    public void The_step_stays_when_the_power_is_cut_and_when_the_build_is_compiled_again()
    {
        var driver = Shorted();
        RunTo(driver, 3 * Second);

        driver.Send(id => new SetPower(id, On: false));
        var off = driver.Slice();
        Assert.Equal(1, PartOf(off, High).DamageStep);

        driver.Send(id => new PlacePart(id, 30, TestParts.Low.Id, null, new WorkbenchPoint(500, 900)));
        driver.Send(id => new SetPower(id, On: true, ReplaySameSeed: true));
        driver.Slice();
        var again = RunTo(driver, 20 * Second);

        // The heat started again from zero; the chip was damaged from the start and goes up from there.
        Assert.True(PartOf(again, High).DamageStep >= 1);
    }

    [Fact]
    public void A_damaged_chip_removed_is_lost_and_an_undo_does_not_repair_it()
    {
        var driver = Shorted();
        RunTo(driver, 3 * Second);
        driver.Send(id => new SetPower(id, On: false));
        driver.Slice();
        var copies = driver.Career.Inventory.Count(TestParts.High.Id, null);

        driver.Send(id => new RemovePart(id, High));
        driver.Slice();
        Assert.Equal(copies, driver.Career.Inventory.Count(TestParts.High.Id, null));
        Assert.False(BuildOf(driver).TryGetPart(High, out _));

        driver.Send(id => new Undo(id));
        var back = driver.Slice();
        Assert.Equal(1, PartOf(back, High).DamageStep);
        Assert.Equal(copies, driver.Career.Inventory.Count(TestParts.High.Id, null));
    }

    [Fact]
    public void A_healthy_chip_removed_goes_back_to_the_inventory()
    {
        var driver = Shorted();
        driver.Send(id => new SetPower(id, On: false));
        driver.Slice();
        var copies = driver.Career.Inventory.Count(TestParts.High.Id, null);

        driver.Send(id => new RemovePart(id, High));
        driver.Slice();

        Assert.Equal(copies + 1, driver.Career.Inventory.Count(TestParts.High.Id, null));
    }

    [Fact]
    public void A_damaged_chip_goes_to_the_programmer_and_comes_back_still_damaged()
    {
        var driver = Shorted();
        driver.Send(id => new PlacePart(id, Programmer, TestParts.Programmer.Id, null, new WorkbenchPoint(1000, 2000)));
        driver.Send(id => new PlacePart(id, Chip, TestParts.Memory.Id, null, default, [new(1, Board, "a3"), new(2, Board, "b3")]));
        driver.Slice();
        driver.Loop.DamageChip(Chip, 2);
        driver.Events();

        driver.Send(id => new MoveChipToProgrammer(id, Chip, Programmer));
        var inProgrammer = driver.Slice();

        Assert.Empty(driver.Events().OfType<Rejected>());
        Assert.Equal(Programmer, BuildOf(driver).TryGetPart(Chip, out var held) ? held.Socket : 0);
        Assert.Equal(2, PartOf(inProgrammer, Chip).DamageStep);

        driver.Send(id => new MovePart(id, Chip, new WorkbenchPoint(0, 0), [new(1, Board, "a3"), new(2, Board, "b3")]));
        var back = driver.Slice();
        Assert.Null(BuildOf(driver).TryGetPart(Chip, out var placed) ? placed.Socket : 0);
        Assert.Equal(2, PartOf(back, Chip).DamageStep);
    }

    [Fact]
    public void The_step_is_saved_with_the_placed_chip_and_comes_back_when_the_career_is_opened_again()
    {
        var data = new DataFolder(_folder.Path);
        var driver = Shorted(data);
        RunTo(driver, 3 * Second);
        driver.Loop.Quit();
        var career = Directory.GetDirectories(Path.Combine(_folder.Path, "saves")).Select(Path.GetFileName).Max()!;

        var file = JsonNode.Parse(File.ReadAllText(data.WorkbenchFile(career, "main")))!["parts"]!.AsArray();
        Assert.Equal(1, (int)file.Single(part => (int)part!["id"]! == High)!["damage"]!);
        Assert.Null(file.Single(part => (int)part!["id"]! == Low)!["damage"]);

        var loaded = data.LoadCareer(career, TestParts.Registry());
        Assert.Equal(1, loaded.MainWorkbench.Build.DamageStep(High));
        var opened = new LoopDriver(loaded);
        Assert.Equal(1, PartOf(opened.Slice(), High).DamageStep);
    }

    [Fact]
    public void A_file_with_a_step_out_of_range_is_unreadable()
    {
        var data = new DataFolder(_folder.Path);
        var driver = Shorted(data);
        RunTo(driver, 3 * Second);
        driver.Loop.Quit();
        var career = Directory.GetDirectories(Path.Combine(_folder.Path, "saves")).Select(Path.GetFileName).Max()!;
        var path = data.WorkbenchFile(career, "main");
        File.WriteAllText(path, File.ReadAllText(path).Replace("\"damage\": 1", "\"damage\": 9"));

        Assert.ThrowsAny<Exception>(() => data.LoadCareer(career, TestParts.Registry()));
    }
}
