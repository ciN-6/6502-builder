using System.Text.Json.Nodes;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Simulation;
using static RetroComputer.Game.Tests.LoopDriver;

namespace RetroComputer.Game.Tests;

/// <summary>
/// What the rules layer makes of a supply burning out from a short: the build keeps it as a burnt part (marked, lost at removal,
/// never repaired by an undo, saved with the workbench), the view is told with the supply's name and the cause, and the trial
/// runs on.
/// </summary>
public sealed class SupplyBurnOutTests : IDisposable
{
    private const int Supplied = 1, Bridge = 10;
    private const long Second = 1_000_000_000;

    private readonly TemporaryFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    private static CircuitPoint Rail(string hole) => CircuitPoint.AtHole(Supplied, hole);

    /// <summary>A supplied board at its powered grade, switched on, its + rail joined to its - rail by a wire.</summary>
    private static LoopDriver Shorted(DataFolder? data = null)
    {
        var driver = new LoopDriver(TestParts.Career(), () => 42, null, data);
        driver.Send(id => new PlacePart(id, Supplied, TestParts.SuppliedBoard.Id, "powered", new WorkbenchPoint(0, 0)));
        driver.Send(id => new AddWire(id, Bridge, TestParts.Wire.Id, null, new WireEnd([Rail("p1")]), new WireEnd([Rail("n2")])));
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

    [Fact]
    public void A_supply_that_burns_out_is_told_with_its_name_and_the_cause_and_kept_by_the_build()
    {
        var driver = Shorted();
        driver.Events();

        var after = RunTo(driver, Second);

        var burnt = Assert.Single(driver.Events().OfType<PartBurntOut>());
        Assert.Equal((Supplied, TestParts.SuppliedBoard.Id, BurnOutCause.SupplyShortCircuit), (burnt.PlacedId, burnt.PartId, burnt.Cause));
        Assert.Equal("test.supply.supplied-board", burnt.ElementNameKey);
        Assert.Equal(TestParts.SuppliedBoard.NameKey, burnt.PartNameKey);
        Assert.InRange(burnt.Time, 0.5 * Second, 0.51 * Second);
        Assert.True(driver.Career.MainWorkbench.Build.IsBurnt(Supplied));
        Assert.True(PartOf(after, Supplied).IsBurnt);
        Assert.True(after.IsPowered);
        Assert.Equal(0, after.TrialsBrokenAt);
        Assert.Equal(NetValue.Z, after.NetValues[after.Topology.NetOf(Rail("p2"))]);
    }

    [Fact]
    public void The_instant_is_the_same_for_the_same_seed_and_build_to_the_nanosecond()
    {
        long Instant()
        {
            var driver = Shorted();
            driver.Events();
            RunTo(driver, Second);
            return driver.Events().OfType<PartBurntOut>().Single().Time;
        }

        Assert.Equal(500_000_000, Instant());
        Assert.Equal(Instant(), Instant());
    }

    [Fact]
    public void A_burnt_supply_stays_burnt_through_a_power_cycle_and_is_not_told_again_and_holds_nothing()
    {
        var driver = Shorted();
        RunTo(driver, Second);
        driver.Events();

        driver.Send(id => new SetPower(id, On: false));
        driver.Slice();
        driver.Send(id => new SetPower(id, On: true, ReplaySameSeed: true));
        driver.Slice();
        var again = RunTo(driver, 3 * Second);

        Assert.Empty(driver.Events().OfType<PartBurntOut>());
        Assert.True(PartOf(again, Supplied).IsBurnt);
        Assert.Equal(NetValue.Z, again.NetValues[again.Topology.NetOf(Rail("n1"))]);
    }

    [Fact]
    public void A_burnt_supply_removed_is_lost_and_an_undo_does_not_repair_it()
    {
        var driver = Shorted();
        RunTo(driver, Second);
        driver.Send(id => new RemoveWire(id, Bridge));
        driver.Slice();
        var copies = driver.Career.Inventory.Count(TestParts.SuppliedBoard.Id, "powered");

        driver.Send(id => new RemovePart(id, Supplied));
        driver.Slice();
        Assert.Equal(copies, driver.Career.Inventory.Count(TestParts.SuppliedBoard.Id, "powered"));
        driver.Send(id => new Undo(id));

        var back = driver.Slice();
        Assert.True(PartOf(back, Supplied).IsBurnt);
        Assert.Equal(copies, driver.Career.Inventory.Count(TestParts.SuppliedBoard.Id, "powered"));
    }

    [Fact]
    public void An_intact_supplied_board_removed_goes_back_to_the_inventory()
    {
        var driver = new LoopDriver();
        driver.Send(id => new PlacePart(id, Supplied, TestParts.SuppliedBoard.Id, "powered", new WorkbenchPoint(0, 0)));
        driver.Slice();
        var copies = driver.Career.Inventory.Count(TestParts.SuppliedBoard.Id, "powered");

        driver.Send(id => new RemovePart(id, Supplied));
        driver.Slice();

        Assert.Equal(copies + 1, driver.Career.Inventory.Count(TestParts.SuppliedBoard.Id, "powered"));
    }

    [Fact]
    public void A_burnt_supply_is_saved_with_the_workbench_and_the_overload_never_is()
    {
        var data = new DataFolder(_folder.Path);
        var driver = Shorted(data);
        RunTo(driver, Second / 4);
        driver.Loop.Quit();
        Assert.False(Saved(data).ContainsKey("burnt"));

        driver = Shorted(data);
        RunTo(driver, Second);
        driver.Loop.Quit();
        var career = Directory.GetDirectories(Path.Combine(_folder.Path, "saves")).Select(Path.GetFileName).Max()!;
        Assert.Equal([Build.WholeBurnElement], Saved(data, career)["burnt"]!.AsArray().Select(element => (int)element!));

        var loaded = data.LoadCareer(career, TestParts.Registry());
        Assert.True(loaded.MainWorkbench.Build.IsBurnt(Supplied));
        var opened = new LoopDriver(loaded);
        opened.Slice();
        opened.Send(id => new SetPower(id, On: true));
        opened.Slice();
        var running = RunTo(opened, 2 * Second);
        Assert.Empty(opened.Events().OfType<PartBurntOut>());
        Assert.Equal(NetValue.Z, running.NetValues[running.Topology.NetOf(Rail("p1"))]);
    }

    private static JsonObject Saved(DataFolder data, string career = "career-1") =>
        JsonNode.Parse(File.ReadAllText(data.WorkbenchFile(career, "main")))!["parts"]!.AsArray()
            .Single(part => (int)part!["id"]! == Supplied)!.AsObject();
}
