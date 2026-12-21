using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Game.Tests;

/// <summary>
/// <see cref="SetControl"/>: operating a control sets a value of the build, saved with it, which the part's chip
/// hears at once; it is not changing the build, so the circuit is not recompiled and the trial runs on.
/// </summary>
public sealed class ControlCommandTests
{
    private const int Lever = 5;

    private static LoopDriver PoweredLever(string grade = "pro")
    {
        var career = TestParts.Career();
        career.Inventory.Add(TestParts.Lever.Id, grade);
        var driver = new LoopDriver(career);
        driver.Send(id => new PlacePart(id, Lever, TestParts.Lever.Id, grade, default));
        driver.Send(id => new SetPower(id, On: true));
        driver.Slice();
        return driver;
    }

    private static NetValue Out(Snapshot snapshot) => snapshot.NetValues[snapshot.Topology.Parts.Single(part => part.Part.Id == Lever).NetOfPin[0]];

    [Fact]
    public void A_control_operated_while_running_reaches_the_chip_at_once_and_the_view_sees_its_value()
    {
        var driver = PoweredLever();
        var before = driver.Slice();
        Assert.Equal(NetValue.Strong0, Out(before));
        var topology = before.Topology;

        driver.Send(id => new SetControl(id, Lever, "push", 1));
        var pressed = driver.Slice();

        Assert.Equal(NetValue.Strong1, Out(pressed));
        Assert.Equal([0, 1], pressed.Topology.Parts.Single().ControlValues);
        Assert.True(pressed.Topology.Version > topology.Version);
        Assert.Equal(topology.NetCount, pressed.Topology.NetCount);

        driver.Send(id => new SetControl(id, Lever, "push", 0));
        Assert.Equal(NetValue.Strong0, Out(driver.Slice()));
        Assert.Empty(driver.Events().OfType<Rejected>());
    }

    [Fact]
    public void Operating_a_control_does_not_break_the_trial_and_changing_the_build_does()
    {
        var driver = PoweredLever();
        for (var slice = 0; slice < 5; slice++)
            driver.Slice();
        var running = driver.Slice();
        Assert.True(running.SimulatedTime > 0);

        driver.Send(id => new SetControl(id, Lever, "level", 1));
        driver.Send(id => new SetControl(id, Lever, "push", 1));
        var operated = driver.Slice();
        Assert.Equal(running.TrialsBrokenAt, operated.TrialsBrokenAt);
        Assert.Equal(NetValue.Strong1, Out(operated));

        driver.Send(id => new PlacePart(id, 6, TestParts.Low.Id, null, new WorkbenchPoint(500, 0)));
        var changed = driver.Slice();
        Assert.True(changed.TrialsBrokenAt > running.TrialsBrokenAt);
        Assert.Equal(operated.SimulatedTime, changed.TrialsBrokenAt);
    }

    [Fact]
    public void A_control_operated_switched_off_is_kept_and_the_chip_starts_from_it_at_power_on()
    {
        var career = TestParts.Career();
        career.Inventory.Add(TestParts.Lever.Id, "pro");
        var driver = new LoopDriver(career);
        driver.Send(id => new PlacePart(id, Lever, TestParts.Lever.Id, "pro", default));
        driver.Send(id => new SetControl(id, Lever, "level", 2));
        driver.Slice();
        Assert.Equal(2, career.MainWorkbench.Build.ControlValue(Lever, "level"));

        driver.Send(id => new SetPower(id, On: true));

        Assert.Equal(NetValue.Strong1, Out(driver.Slice()));
    }

    [Fact]
    public void A_selector_turns_only_to_the_positions_the_part_s_grade_opens()
    {
        var driver = PoweredLever(grade: "basic");

        driver.Send(id => new SetControl(id, Lever, "level", 1));
        var refused = driver.Send(id => new SetControl(id, Lever, "level", 2));
        driver.Slice();

        var rejected = Assert.IsType<Rejected>(Assert.Single(driver.Events().OfType<Rejected>()));
        Assert.Equal((refused, RejectionKeys.NoSuchControlValue), (rejected.CommandId, rejected.MessageKey));
        Assert.Equal(1, driver.Career.MainWorkbench.Build.ControlValue(Lever, "level"));
    }

    [Fact]
    public void A_control_set_in_the_same_batch_as_its_part_is_placed_reaches_the_running_chip()
    {
        var driver = PoweredLever();
        driver.Career.Inventory.Add(TestParts.Lever.Id, "pro");

        driver.Send(id => new PlacePart(id, 6, TestParts.Lever.Id, "pro", new WorkbenchPoint(500, 0)));
        driver.Send(id => new SetControl(id, 6, "push", 1));
        var snapshot = driver.Slice();

        var placed = snapshot.Topology.Parts.Single(part => part.Part.Id == 6);
        Assert.Equal([0, 1], placed.ControlValues);
        Assert.Equal(NetValue.Strong1, snapshot.NetValues[placed.NetOfPin[0]]);
    }

    [Fact]
    public void Equipment_a_tech_hands_out_comes_at_its_first_grade_and_is_placed_at_no_other()
    {
        var career = new Career();
        var tech = new TechData("test.lever-tech", "test.tech.lever", unlockConditions: [], batch: [new(TestParts.Lever.Id, 1)], source: "test");
        var driver = new LoopDriver(career, techs: new TechTree([tech], TestParts.Registry()));

        var start = driver.Slice();
        Assert.Equal(1, career.Inventory.Count(TestParts.Lever.Id, "basic"));
        Assert.Equal([new KeyValuePair<PartAtGrade, int>(new(TestParts.Lever.Id, "basic"), 1)], start.Career.Inventory);

        var refused = driver.Send(id => new PlacePart(id, Lever, TestParts.Lever.Id, "pro", default));
        driver.Send(id => new PlacePart(id, Lever, TestParts.Lever.Id, "basic", default));
        var placed = driver.Slice();

        var rejected = Assert.IsType<Rejected>(Assert.Single(driver.Events().OfType<Rejected>()));
        Assert.Equal((refused, RejectionKeys.NotInInventory), (rejected.CommandId, rejected.MessageKey));
        Assert.Equal("basic", Assert.Single(placed.Topology.Parts).Part.Grade);
    }
}
