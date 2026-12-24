using System.Text.Json.Nodes;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Simulation;
using static RetroComputer.Game.Tests.LoopDriver;

namespace RetroComputer.Game.Tests;

/// <summary>
/// What the rules layer makes of the Heat of a chip: the snapshot carries it, a chip that burns out is kept by the build, told
/// to the view with its cause and does not break the trial, and is replaced as any burnt part is; the save keeps it, never the Heat.
/// </summary>
public sealed class ChipHeatTests : IDisposable
{
    private const int High = 2, Low = 5, Chip = 21, Programmer = 20;
    private const long Second = 1_000_000_000;

    private readonly TemporaryFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    /// <summary>A chip (<see cref="TestParts.High"/>, a DIP) driving strip a high against a module driving it low; switched on.</summary>
    private static LoopDriver Shorted(DataFolder? data = null, TechTree? techs = null)
    {
        var career = TestParts.Career();
        career.Inventory.Add(TestParts.Memory.Id);
        career.Inventory.Add(TestParts.Programmer.Id);
        var driver = new LoopDriver(career, () => 42, techs, data);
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

    private static float HeatOf(Snapshot snapshot, int placedId)
    {
        for (var p = 0; p < snapshot.Topology.Parts.Length; p++)
        {
            if (snapshot.Topology.Parts[p].Part.Id == placedId)
                return snapshot.Heats[p];
        }
        throw new ArgumentException($"No part {placedId}.", nameof(placedId));
    }

    private static TopologyPart PartOf(Snapshot snapshot, int placedId) => snapshot.Topology.Parts.Single(part => part.Part.Id == placedId);

    [Fact]
    public void The_snapshot_carries_the_heat_of_each_chip_and_nothing_for_a_module()
    {
        var driver = Shorted();

        var snapshot = RunTo(driver, 2 * Second);

        Assert.Equal(snapshot.Topology.PartCount, snapshot.Heats.Length);
        var expected = 4 * (1 - Math.Exp(-snapshot.SimulatedTime / ChipHeat.TimeConstantNanoseconds));
        Assert.Equal(expected, HeatOf(snapshot, High), 3);
        Assert.Equal(0, HeatOf(snapshot, Low));
        Assert.Equal(0, HeatOf(snapshot, Board));
    }

    [Fact]
    public void The_heat_is_zero_while_switched_off_and_after_cutting_the_power()
    {
        var driver = Shorted();
        Assert.True(HeatOf(RunTo(driver, Second), High) > 0.1);

        driver.Send(id => new SetPower(id, On: false));
        var off = driver.Slice();

        Assert.All(off.Heats.ToArray(), heat => Assert.Equal(0, heat));
    }

    [Fact]
    public void A_chip_that_burns_out_is_told_with_its_cause_kept_by_the_build_and_the_trial_runs_on()
    {
        var driver = Shorted();
        driver.Events();

        var after = RunTo(driver, 11 * Second);

        var burnt = Assert.Single(driver.Events().OfType<PartBurntOut>());
        Assert.Equal((High, TestParts.High.Id, BurnOutCause.ShortCircuit), (burnt.PlacedId, burnt.PartId, burnt.Cause));
        Assert.Equal(TestParts.High.NameKey, burnt.PartNameKey);
        Assert.Null(burnt.ElementNameKey);
        Assert.InRange(burnt.Time, 9.9 * Second, 10.1 * Second);
        Assert.True(driver.Career.MainWorkbench.Build.IsWholeBurnt(High));
        Assert.True(driver.Career.MainWorkbench.Build.IsBurnt(High));
        Assert.True(PartOf(after, High).IsBurnt);
        Assert.True(PartOf(after, High).IsWholeBurnt);
        Assert.Equal(1, HeatOf(after, High));
        Assert.True(after.IsPowered);
        Assert.Equal(0, after.TrialsBrokenAt);

        // The module drives alone now: no conflict is left to flash.
        Assert.Equal(NetValue.Strong0, ValueAtPin(after, High, 1));
        Assert.DoesNotContain(true, driver.Slice().PinConflicts.ToArray());
    }

    [Fact]
    public void A_burnt_chip_stays_burnt_through_a_recompilation_and_a_power_cycle_and_is_not_told_again()
    {
        var driver = Shorted();
        RunTo(driver, 11 * Second);
        driver.Events();

        driver.Send(id => new PlacePart(id, 30, TestParts.Low.Id, null, new WorkbenchPoint(500, 900)));
        driver.Slice();
        driver.Send(id => new SetPower(id, On: false));
        driver.Slice();
        driver.Send(id => new SetPower(id, On: true, ReplaySameSeed: true));
        driver.Slice();
        var again = RunTo(driver, 15 * Second);

        Assert.Empty(driver.Events().OfType<PartBurntOut>());
        Assert.True(PartOf(again, High).IsWholeBurnt);
        Assert.Equal(NetValue.Strong0, ValueAtPin(again, High, 1));
    }

    [Fact]
    public void A_burnt_chip_removed_is_lost_and_an_undo_does_not_repair_it()
    {
        var driver = Shorted();
        RunTo(driver, 11 * Second);
        var copies = driver.Career.Inventory.Count(TestParts.High.Id, null);

        driver.Send(id => new RemovePart(id, High));
        driver.Slice();
        Assert.Equal(copies, driver.Career.Inventory.Count(TestParts.High.Id, null));
        driver.Send(id => new Undo(id));

        var back = driver.Slice();
        Assert.True(PartOf(back, High).IsWholeBurnt);
        Assert.Equal(copies, driver.Career.Inventory.Count(TestParts.High.Id, null));
    }

    [Fact]
    public void A_burnt_chip_is_refused_by_the_programmer()
    {
        var driver = Shorted();
        driver.Send(id => new PlacePart(id, Programmer, TestParts.Programmer.Id, null, new WorkbenchPoint(1000, 2000)));
        driver.Send(id => new PlacePart(id, Chip, TestParts.Memory.Id, null, default, [new(1, Board, "a3"), new(2, Board, "b3")]));
        driver.Slice();
        driver.Loop.BurnWhole(Chip);
        driver.Events();

        var command = driver.Send(id => new MoveChipToProgrammer(id, Chip, Programmer));
        driver.Slice();

        var rejected = Assert.Single(driver.Events().OfType<Rejected>());
        Assert.Equal((command, RejectionKeys.ChipBurnt), (rejected.CommandId, rejected.MessageKey));
        Assert.Equal(EventArgument.Key("part", TestParts.Memory.NameKey), rejected.Argument("part"));
        Assert.Null(driver.Career.MainWorkbench.Build.TryGetPart(Chip, out var chip) ? chip.Socket : 0);
    }

    [Fact]
    public void A_burnt_chip_is_saved_with_the_workbench_and_the_heat_never_is()
    {
        var data = new DataFolder(_folder.Path);
        var driver = Shorted(data);
        RunTo(driver, 5 * Second);
        driver.Loop.Quit();
        Assert.DoesNotContain("heat", File.ReadAllText(data.WorkbenchFile("career-1", "main")), StringComparison.OrdinalIgnoreCase);
        Assert.False(Saved(data).ContainsKey("burnt"));

        driver = Shorted(data);
        RunTo(driver, 11 * Second);
        driver.Loop.Quit();
        var career = Directory.GetDirectories(Path.Combine(_folder.Path, "saves")).Select(Path.GetFileName).Max()!;
        var file = File.ReadAllText(data.WorkbenchFile(career, "main"));
        Assert.DoesNotContain("heat", file, StringComparison.OrdinalIgnoreCase);
        Assert.Equal([Build.WholeBurnElement], Saved(data, career)["burnt"]!.AsArray().Select(element => (int)element!));

        var loaded = data.LoadCareer(career, TestParts.Registry());
        Assert.True(loaded.MainWorkbench.Build.IsWholeBurnt(High));
        var opened = new LoopDriver(loaded);
        Assert.True(PartOf(opened.Slice(), High).IsWholeBurnt);
        opened.Send(id => new SetPower(id, On: true));
        opened.Slice();
        var running = RunTo(opened, 15 * Second);
        Assert.Empty(opened.Events().OfType<PartBurntOut>());
        Assert.Equal(NetValue.Strong0, ValueAtPin(running, High, 1));
        Assert.Equal(1, HeatOf(running, High));
    }

    private static JsonObject Saved(DataFolder data, string career = "career-1") =>
        JsonNode.Parse(File.ReadAllText(data.WorkbenchFile(career, "main")))!["parts"]!.AsArray()
            .Single(part => (int)part!["id"]! == High)!.AsObject();
}
