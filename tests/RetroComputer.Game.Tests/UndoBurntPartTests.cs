using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Simulation;
using static RetroComputer.Game.Tests.LoopDriver;

namespace RetroComputer.Game.Tests;

/// <summary>
/// A part that burns out changes the build outside the journal: no step is stacked and the stacks are kept; no undo
/// repairs it; taken off by an undo, it is lost like any burnt-out part, so the redo that puts it back needs a copy.
/// </summary>
public sealed class UndoBurntPartTests
{
    private const int Lever = 5, Inverter = 3, WireId = 10;

    /// <summary>Sells the lever at its pro grade, once its follower has unlocked.</summary>
    private static readonly TechData Opening = new(
        "test.opening", "test.tech.opening",
        unlockConditions: [],
        batch: [],
        successConditions: [new SuccessCondition("test.opening.validation", "work-units-per-second", 0)],
        unlockedParts: [new UnlockedPart(TestParts.Lever.Id, "pro")],
        source: "test/techs/opening.json");

    private static LoopDriver WithLever(long cents = 10_000)
    {
        var career = TestParts.Career();
        career.Money = new Money(cents);
        career.Inventory.Add(TestParts.Lever.Id, "pro");
        var follower = TestTechs.Follower(Opening);
        career.RestoreUnlocked(follower.Id);
        var driver = new LoopDriver(career, techs: TestTechs.Tree(Opening, follower));
        driver.Send(id => new PlacePart(id, Lever, TestParts.Lever.Id, "pro", new WorkbenchPoint(120, 340)));
        driver.Slice();
        driver.Events();
        return driver;
    }

    private static bool IsBurnt(LoopDriver driver, int id) => driver.Career.MainWorkbench.Build.IsBurnt(id);

    private static int Copies(LoopDriver driver) => driver.Career.Inventory.Count(TestParts.Lever.Id, "pro");

    private static void Burn(LoopDriver driver, int id)
    {
        driver.Loop.BurnOut(id);
        driver.Slice();
    }

    [Fact]
    public void A_part_that_burns_out_keeps_both_stacks_and_stacks_nothing()
    {
        var driver = WithLever();
        driver.Send(id => new MovePart(id, Lever, new WorkbenchPoint(500, 500)));
        driver.Send(id => new Undo(id));
        var before = driver.Slice().Undo;
        Assert.True(before.CanUndo && before.CanRedo);

        Burn(driver, Lever);

        var after = driver.Slice().Undo;
        Assert.True(IsBurnt(driver, Lever));
        Assert.True(after.CanUndo);
        Assert.True(after.CanRedo);
        Assert.Equal(before.Version, after.Version);
        Assert.Equal(before.NextUndo, after.NextUndo);
    }

    [Fact]
    public void A_burnt_part_stays_burnt_through_the_undo_and_the_redo_of_a_step_that_moves_it()
    {
        var driver = WithLever();
        driver.Send(id => new MovePart(id, Lever, new WorkbenchPoint(500, 500)));
        driver.Slice();
        Burn(driver, Lever);

        driver.Send(id => new Undo(id));
        var undone = driver.Slice().Topology.Parts.Single();
        Assert.Equal(new WorkbenchPoint(120, 340), undone.Part.Position);
        Assert.True(IsBurnt(driver, Lever));

        driver.Send(id => new Redo(id));
        driver.Slice();
        Assert.True(IsBurnt(driver, Lever));
    }

    [Fact]
    public void A_burnt_part_taken_off_by_an_undo_is_lost_and_no_copy_goes_back_to_the_inventory()
    {
        var driver = WithLever();
        var copies = Copies(driver);
        Burn(driver, Lever);

        driver.Send(id => new Undo(id));
        var undone = driver.Slice();

        Assert.Empty(undone.Topology.Parts);
        Assert.Equal(copies, Copies(driver));
        Assert.False(IsBurnt(driver, Lever));
    }

    [Fact]
    public void A_redo_that_puts_back_a_lost_part_takes_a_copy_and_gives_an_intact_part()
    {
        var driver = WithLever();
        Burn(driver, Lever);
        driver.Send(id => new Undo(id));
        driver.Slice();
        driver.Career.Inventory.Add(TestParts.Lever.Id, "pro");
        var copies = Copies(driver);

        driver.Send(id => new Redo(id));
        var redone = driver.Slice();

        Assert.Single(redone.Topology.Parts);
        Assert.Equal(copies - 1, Copies(driver));
        Assert.False(IsBurnt(driver, Lever));
    }

    [Fact]
    public void A_redo_that_puts_back_a_lost_part_asks_to_buy_a_fresh_one_when_the_inventory_has_none_and_buys_it_with_buy_missing()
    {
        var driver = WithLever();
        Burn(driver, Lever);
        driver.Send(id => new Undo(id));
        driver.Slice();
        Assert.Equal(0, Copies(driver));
        driver.Events();
        var money = driver.Slice().Career.Money;

        driver.Send(id => new Redo(id));
        var refused = driver.Slice();
        var needed = Assert.IsType<CopyNeeded>(Assert.Single(driver.Events()));
        Assert.Equal(UndoDirection.Redo, needed.Direction);
        Assert.Equal(TestParts.Lever.Id, needed.PartId);
        Assert.Equal("pro", needed.Grade);
        Assert.Empty(refused.Topology.Parts);
        Assert.True(refused.Undo.CanRedo);

        driver.Send(id => new Redo(id, BuyMissing: true));
        var bought = driver.Slice();
        Assert.IsType<Redone>(Assert.Single(driver.Events()));

        Assert.Single(bought.Topology.Parts);
        Assert.False(IsBurnt(driver, Lever));
        Assert.Equal(0, Copies(driver));
        Assert.Equal(money.Cents - needed.Price.Cents, bought.Career.Money.Cents);
    }

    [Fact]
    public void Removing_a_burnt_part_loses_it_and_undoing_the_removal_takes_no_copy_and_puts_it_back_still_burnt()
    {
        var driver = WithLever();
        Burn(driver, Lever);
        var copies = Copies(driver);

        driver.Send(id => new RemovePart(id, Lever));
        driver.Slice();
        Assert.Equal(copies, Copies(driver));

        driver.Career.Inventory.Add(TestParts.Lever.Id, "pro");
        driver.Send(id => new Undo(id));
        driver.Slice();
        Assert.Equal(copies + 1, Copies(driver));
        Assert.True(IsBurnt(driver, Lever));

        driver.Send(id => new Redo(id));
        var gone = driver.Slice();
        Assert.Empty(gone.Topology.Parts);
        Assert.Equal(copies + 1, Copies(driver));
    }

    [Fact]
    public void Undoing_the_removal_of_a_burnt_part_needs_no_copy_and_each_cycle_leaves_the_inventory_as_it_is()
    {
        var driver = WithLever();
        Burn(driver, Lever);
        driver.Send(id => new RemovePart(id, Lever));
        driver.Slice();
        driver.Events();
        Assert.Equal(0, Copies(driver));

        for (var cycle = 0; cycle < 3; cycle++)
        {
            driver.Send(id => new Undo(id));
            Assert.Single(driver.Slice().Topology.Parts);
            Assert.True(IsBurnt(driver, Lever));
            Assert.Equal(0, Copies(driver));
            driver.Send(id => new Redo(id));
            Assert.Empty(driver.Slice().Topology.Parts);
            Assert.Equal(0, Copies(driver));
        }
        Assert.Empty(driver.Events().OfType<CopyNeeded>());
    }

    [Fact]
    public void Redoing_the_removal_of_a_part_that_burnt_in_the_meantime_loses_it()
    {
        var driver = WithLever();
        driver.Send(id => new RemovePart(id, Lever));
        driver.Send(id => new Undo(id));
        driver.Slice();
        var copies = Copies(driver);
        Burn(driver, Lever);

        driver.Send(id => new Redo(id));
        var gone = driver.Slice();

        Assert.Empty(gone.Topology.Parts);
        Assert.Equal(copies, Copies(driver));
    }

    [Fact]
    public void Redoing_the_removal_of_an_intact_part_gives_its_copy_back()
    {
        var driver = WithLever();
        driver.Send(id => new RemovePart(id, Lever));
        driver.Send(id => new Undo(id));
        driver.Slice();
        var copies = Copies(driver);

        driver.Send(id => new Redo(id));
        driver.Slice();

        Assert.Equal(copies + 1, Copies(driver));
    }

    [Fact]
    public void Undoing_the_wire_that_burnt_a_part_removes_the_wire_and_leaves_the_part_burnt()
    {
        var driver = new LoopDriver();
        driver.PlaceInverterCircuit();
        driver.Send(id => new AddWire(id, WireId, TestParts.Wire.Id, null, Hole("a3"), Hole("b3")));
        driver.Slice();
        Assert.Empty(driver.Events());
        var wires = driver.Slice().Career.Copies(TestParts.Wire.Id);
        Burn(driver, Inverter);

        driver.Send(id => new Undo(id));
        var undone = driver.Slice();

        Assert.Empty(undone.Topology.Wires);
        Assert.Equal(wires + 1, driver.Slice().Career.Copies(TestParts.Wire.Id));
        Assert.True(IsBurnt(driver, Inverter));
        Assert.True(undone.Undo.CanRedo);
    }
}
