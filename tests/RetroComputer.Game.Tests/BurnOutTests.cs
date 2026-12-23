using System.Text.Json.Nodes;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Simulation;
using static RetroComputer.Game.Tests.LoopDriver;

namespace RetroComputer.Game.Tests;

/// <summary>
/// What the rules layer makes of an element the engine burns out: the build keeps which one, the view is told, the power
/// stays on and the trial runs on; it is saved, its overload never is.
/// </summary>
public sealed class BurnOutTests : IDisposable
{
    private const int Lights = 5, Meter = 7;
    private const long Second = 1_000_000_000;

    private static readonly TestValidation Ticks = new("test.count", TestParts.Meter.Id, 5_000_000);

    private static readonly TechData Demanding = new(
        "test.demanding", "test.tech.demanding", [], successConditions: [new SuccessCondition(Ticks.Id, "work-units-per-second", 1e9)], source: "demanding.json");

    private readonly TemporaryFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    /// <summary>Lights from strip a, at 5 V, to strip b, at 0 V, and a meter that counts; switched on.</summary>
    private static LoopDriver Overloaded(DataFolder? data = null)
    {
        var career = TestParts.Career();
        career.Inventory.Add(TestParts.Meter.Id);
        var driver = new LoopDriver(career, () => 42, new TechTree([Demanding], TestParts.Registry(), [Ticks]), data);
        driver.PlaceInverterCircuit();
        driver.Send(id => new PlacePart(id, Lights, TestParts.Lights.Id, null, default, [new(1, Board, "a3"), new(2, Board, "b3")]));
        driver.Send(id => new PlacePart(id, Meter, TestParts.Meter.Id, null, new WorkbenchPoint(0, 900)));
        driver.Send(id => new SetPower(id, On: true));
        driver.Slice();
        return driver;
    }

    /// <summary>Runs slices of 4 ms until the simulated time given.</summary>
    private static Snapshot RunTo(LoopDriver driver, long time)
    {
        Snapshot snapshot;
        do snapshot = driver.Slice();
        while (snapshot.SimulatedTime < time);
        return snapshot;
    }

    private static TopologyPart PartOf(Snapshot snapshot) => snapshot.Topology.Parts.Single(part => part.Part.Id == Lights);

    private static float[] Overloads(Snapshot snapshot) =>
        snapshot.Overloads.Slice(PartOf(snapshot).ElementOffset, TestParts.Lights.ElementCount).ToArray();

    [Fact]
    public void An_element_that_burns_out_is_told_kept_by_the_build_and_shown_while_the_trial_runs_on()
    {
        var driver = Overloaded();
        var running = RunTo(driver, Second);
        Assert.Equal([0, 0.5f], Overloads(running).Select(overload => MathF.Round(overload, 2)));
        Assert.False(PartOf(running).IsBurnt);
        var version = running.Topology.Version;
        driver.Events();

        var after = RunTo(driver, 3 * Second);

        Assert.Equal(
            [new PartBurntOut(2 * Second, Lights, TestParts.Lights.Id, TestParts.Lights.NameKey, 1, "test.element.backlight")],
            driver.Events());
        Assert.Equal([1], PartOf(after).BurntElements);
        Assert.Equal([0, 0], Overloads(after));
        Assert.True(after.Topology.Version > version);
        Assert.Equal([1], driver.Career.MainWorkbench.Build.BurntElements(Lights));
        Assert.True(driver.Career.MainWorkbench.Build.IsBurnt(Lights));

        // The power stays on, and the trial opened at power-on has counted every microsecond.
        Assert.True(after.IsPowered);
        Assert.Equal((0, 0), (after.TrialsBrokenAt, after.TrialOf(Ticks.Id).Start));
        Assert.InRange(after.TrialOf(Ticks.Id).Progress, 2_999_000, 3_005_000);
    }

    [Fact]
    public void A_part_the_player_named_burns_out_with_its_name_told_beside_its_model_s_and_the_rename_changes_nothing_while_it_runs()
    {
        var driver = Overloaded();
        RunTo(driver, Second);
        driver.Events();

        driver.Send(id => new RenamePart(id, Lights, "Status"));
        RunTo(driver, 3 * Second);

        var burnt = Assert.Single(driver.Events().OfType<PartBurntOut>());
        Assert.Equal(("Status", TestParts.Lights.NameKey), (burnt.Name, burnt.PartNameKey));
        Assert.Equal(2 * Second, burnt.Time);
    }

    [Fact]
    public void Cutting_the_power_takes_the_overload_back_to_zero()
    {
        var driver = Overloaded();
        RunTo(driver, 3 * Second / 2);
        driver.Events();

        driver.Send(id => new SetPower(id, On: false));
        Assert.Equal([0, 0], Overloads(driver.Slice()));
        driver.Send(id => new SetPower(id, On: true, ReplaySameSeed: true));
        driver.Slice();
        var again = RunTo(driver, 3 * Second / 2);

        Assert.False(PartOf(again).IsBurnt);
        Assert.Equal(0.75, Overloads(again)[1], 0.01);
        RunTo(driver, 3 * Second);
        Assert.Equal(2 * Second, Assert.Single(driver.Events().OfType<PartBurntOut>()).Time);
    }

    [Fact]
    public void A_change_to_the_build_keeps_the_overload_and_what_burnt_stays_open()
    {
        var driver = Overloaded();
        RunTo(driver, Second);
        driver.Send(id => new PlacePart(id, 20, TestParts.Low.Id, null, new WorkbenchPoint(500, 900)));
        Assert.InRange(Overloads(driver.Slice())[1], 0.5, 0.51);
        RunTo(driver, 3 * Second);
        Assert.Equal(2 * Second, Assert.Single(driver.Events().OfType<PartBurntOut>()).Time);

        driver.Send(id => new Undo(id));
        var after = RunTo(driver, 8 * Second);

        Assert.Equal([1], PartOf(after).BurntElements);
        Assert.Empty(driver.Events().OfType<PartBurntOut>());
    }

    [Fact]
    public void A_part_removed_burnt_is_lost_and_comes_back_burnt_with_an_undo_the_same_element()
    {
        var driver = Overloaded();
        RunTo(driver, 3 * Second);
        var copies = driver.Career.Inventory.Count(TestParts.Lights.Id, null);

        driver.Send(id => new RemovePart(id, Lights));
        driver.Slice();
        Assert.Equal(copies, driver.Career.Inventory.Count(TestParts.Lights.Id, null));
        driver.Send(id => new Undo(id));

        Assert.Equal([1], PartOf(driver.Slice()).BurntElements);
    }

    [Fact]
    public void What_burnt_is_saved_with_the_workbench_and_the_overload_is_not()
    {
        var data = new DataFolder(_folder.Path);
        var driver = Overloaded(data);
        RunTo(driver, Second);
        driver.Loop.Quit();
        Assert.False(Saved(data).ContainsKey("burnt"));
        Assert.Equal(
            ["id", "part", "grade", "shape", "x", "y", "pins"], Saved(data).Select(member => member.Key));

        driver = Overloaded(data);
        RunTo(driver, 3 * Second);
        driver.Loop.Quit();
        var career = Directory.GetDirectories(Path.Combine(_folder.Path, "saves")).Select(Path.GetFileName).Max()!;
        Assert.Equal([1], Saved(data, career)["burnt"]!.AsArray().Select(element => (int)element!));

        var loaded = data.LoadCareer(career, TestParts.Registry());
        Assert.Equal([1], loaded.MainWorkbench.Build.BurntElements(Lights));
        var opened = new LoopDriver(loaded);
        var off = opened.Slice();
        Assert.Equal([1], PartOf(off).BurntElements);
        Assert.False(off.IsPowered);
        opened.Send(id => new SetPower(id, On: true));
        opened.Slice();
        RunTo(opened, 5 * Second);
        Assert.Empty(opened.Events().OfType<PartBurntOut>());
    }

    [Fact]
    public void A_burnt_element_s_number_below_zero_is_refused_as_an_unreadable_file()
    {
        var data = new DataFolder(_folder.Path);
        var driver = Overloaded(data);
        driver.Loop.Quit();
        var path = data.WorkbenchFile("career-1", "main");
        var workbench = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        workbench["parts"]!.AsArray().Single(part => (int)part!["id"]! == Lights)!["burnt"] = new JsonArray(-1);
        File.WriteAllText(path, workbench.ToJsonString());

        Assert.Equal(RejectionKeys.SaveUnreadable, Assert.Throws<SaveRefusedException>(() => data.LoadCareer("career-1", TestParts.Registry())).MessageKey);
    }

    private static JsonObject Saved(DataFolder data, string career = "career-1") =>
        JsonNode.Parse(File.ReadAllText(data.WorkbenchFile(career, "main")))!["parts"]!.AsArray()
            .Single(part => (int)part!["id"]! == Lights)!.AsObject();
}
