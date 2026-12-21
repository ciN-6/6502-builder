using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Game.Tests;

/// <summary>
/// An undo or a redo that must take a copy the inventory no longer holds changes nothing and says so (<see cref="CopyNeeded"/>);
/// asked again with <c>BuyMissing</c>, it buys the copy at the step's grade and plays the step together, or does neither.
/// </summary>
public sealed class UndoMissingCopyTests
{
    private const int Knob = 5, Lever = 6;

    /// <summary>Sells the knob at its good grade (3.00) and the lever at its basic and pro grades (1.00, 9.00).</summary>
    private static readonly TechData Opening = new(
        "test.opening", "test.tech.opening",
        unlockConditions: [],
        batch: [new(TestParts.Lever.Id, 1)],
        successConditions: [new SuccessCondition("test.opening.validation", "work-units-per-second", 0)],
        unlockedParts: [new UnlockedPart(TestParts.Knob.Id, "good"), new UnlockedPart(TestParts.Lever.Id, "pro")],
        source: "test/techs/opening.json");

    private static LoopDriver Driver(long cents = 10_000)
    {
        var career = TestParts.Career();
        career.Money = new Money(cents);
        var follower = TestTechs.Follower(Opening);
        career.RestoreUnlocked(follower.Id);
        var driver = new LoopDriver(career, techs: TestTechs.Tree(Opening, follower));
        driver.Slice();
        driver.Events();
        return driver;
    }

    /// <summary>A knob placed and undone, its copy then gone from the inventory: a redo needs a copy it lacks.</summary>
    private static LoopDriver KnobToRedo(long cents = 10_000)
    {
        var driver = Driver(cents);
        driver.Send(id => new PlacePart(id, Knob, TestParts.Knob.Id, "good", new WorkbenchPoint(300, 400)));
        driver.Send(id => new Undo(id));
        driver.Slice();
        Assert.True(driver.Career.Inventory.TryTake(TestParts.Knob.Id, "good"));
        driver.Events();
        return driver;
    }

    /// <summary>A pro lever placed and removed, its copy then gone: an undo needs a copy it lacks.</summary>
    private static LoopDriver LeverToUndo(long cents)
    {
        var driver = Driver(cents);
        driver.Career.Inventory.Add(TestParts.Lever.Id, "pro");
        driver.Send(id => new PlacePart(id, Lever, TestParts.Lever.Id, "pro", default));
        driver.Send(id => new RemovePart(id, Lever));
        driver.Slice();
        Assert.True(driver.Career.Inventory.TryTake(TestParts.Lever.Id, "pro"));
        driver.Events();
        return driver;
    }

    [Fact]
    public void A_redo_that_lacks_its_copy_changes_nothing_and_asks_to_buy_it_at_its_grade_and_current_price()
    {
        var driver = KnobToRedo();
        var before = driver.Slice();
        driver.Events();

        driver.Send(id => new Redo(id));
        var after = driver.Slice();

        Assert.Empty(after.Topology.Parts);
        Assert.Equal(before.Career.Money, after.Career.Money);
        Assert.Equal(0, driver.Career.Inventory.Count(TestParts.Knob.Id, "good"));
        Assert.True(after.Undo.CanRedo);
        Assert.False(after.Undo.CanUndo);
        Assert.Equal(before.Undo.Version, after.Undo.Version);
        var needed = Assert.IsType<CopyNeeded>(Assert.Single(driver.Events()));
        Assert.Equal(UndoDirection.Redo, needed.Direction);
        Assert.Equal(UndoKeys.PlacePart, needed.Step.Key);
        Assert.Equal(TestParts.Knob.Id, needed.PartId);
        Assert.Equal("good", needed.Grade);
        Assert.Equal(new Money(300), needed.Price);
    }

    [Fact]
    public void An_undo_that_lacks_its_copy_asks_the_same_and_changes_nothing()
    {
        var driver = LeverToUndo(10_000);

        driver.Send(id => new Undo(id));
        var after = driver.Slice();

        Assert.Empty(after.Topology.Parts);
        Assert.True(after.Undo.CanUndo);
        var needed = Assert.IsType<CopyNeeded>(Assert.Single(driver.Events()));
        Assert.Equal(UndoDirection.Undo, needed.Direction);
        Assert.Equal(UndoKeys.RemovePart, needed.Step.Key);
        Assert.Equal("pro", needed.Grade);
        Assert.Equal(new Money(900), needed.Price);
    }

    [Fact]
    public void Buying_the_missing_copy_plays_the_step_with_it_and_the_money_stays_spent()
    {
        var driver = KnobToRedo();
        var before = driver.Slice();

        driver.Send(id => new Redo(id, BuyMissing: true));
        var redone = driver.Slice();

        var part = Assert.Single(redone.Topology.Parts);
        Assert.Equal(Knob, part.Part.Id);
        Assert.Equal("good", part.Part.Grade);
        Assert.Equal(new Money(before.Career.Money.Cents - 300), redone.Career.Money);
        Assert.Equal(0, driver.Career.Inventory.Count(TestParts.Knob.Id, "good"));
        Assert.IsType<Redone>(Assert.Single(driver.Events()));

        driver.Send(id => new Undo(id));
        var undone = driver.Slice();
        Assert.Empty(undone.Topology.Parts);
        Assert.Equal(redone.Career.Money, undone.Career.Money);
        Assert.Equal(1, undone.Career.Copies(TestParts.Knob.Id, "good"));
    }

    [Fact]
    public void Buying_for_an_undo_takes_the_copy_back_out_of_the_money_once()
    {
        var driver = LeverToUndo(10_000);

        driver.Send(id => new Undo(id, BuyMissing: true));
        var undone = driver.Slice();

        Assert.Equal(Lever, Assert.Single(undone.Topology.Parts).Part.Id);
        Assert.Equal(new Money(10_000 - 900), undone.Career.Money);
        Assert.Equal(UndoKeys.PlacePart, undone.Undo.NextUndo!.Key);
        Assert.Equal(UndoKeys.RemovePart, undone.Undo.NextRedo!.Key);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-500)]
    public void Without_money_for_it_the_purchase_is_refused_with_its_own_key_and_nothing_changes(long cents)
    {
        var driver = LeverToUndo(cents);
        var before = driver.Slice();
        driver.Events();

        var command = driver.Send(id => new Undo(id, BuyMissing: true));
        var after = driver.Slice();

        var rejected = Assert.IsType<Rejected>(Assert.Single(driver.Events()));
        Assert.Equal(command, rejected.CommandId);
        Assert.Equal(RejectionKeys.MoneyNotPositive, rejected.MessageKey);
        Assert.Empty(after.Topology.Parts);
        Assert.Equal(before.Career.Money, after.Career.Money);
        Assert.Equal(0, driver.Career.Inventory.Count(TestParts.Lever.Id, "pro"));
        Assert.True(after.Undo.CanUndo);
        Assert.Equal(before.Undo.Version, after.Undo.Version);
    }

    [Fact]
    public void Asking_to_buy_when_nothing_is_missing_buys_nothing()
    {
        var driver = Driver();
        driver.Send(id => new PlacePart(id, Knob, TestParts.Knob.Id, "good", default));
        var placed = driver.Slice();

        driver.Send(id => new Undo(id, BuyMissing: true));
        var undone = driver.Slice();

        Assert.Equal(placed.Career.Money, undone.Career.Money);
        Assert.Equal(1, undone.Career.Copies(TestParts.Knob.Id, "good"));
        Assert.Empty(undone.Topology.Parts);
    }

    [Fact]
    public void Asking_to_buy_with_nothing_to_redo_does_nothing_and_says_nothing()
    {
        var driver = Driver();
        var before = driver.Slice();

        driver.Send(id => new Redo(id, BuyMissing: true));
        var after = driver.Slice();

        Assert.Empty(driver.Events());
        Assert.Equal(before.Career.Money, after.Career.Money);
    }

    /// <summary>A pro lever placed and removed, its copy gone, and no tech sells the pro grade.</summary>
    private static LoopDriver LeverNotOnSale()
    {
        var career = TestParts.Career();
        career.Money = new Money(10_000);
        career.Inventory.Add(TestParts.Lever.Id, "pro");
        var driver = new LoopDriver(career, techs: TestTechs.Tree());
        driver.Send(id => new PlacePart(id, Lever, TestParts.Lever.Id, "pro", default));
        driver.Send(id => new RemovePart(id, Lever));
        driver.Slice();
        Assert.True(driver.Career.Inventory.TryTake(TestParts.Lever.Id, "pro"));
        driver.Events();
        return driver;
    }

    [Fact]
    public void A_copy_the_shop_does_not_sell_yet_is_asked_with_the_reason_it_cannot_be_bought()
    {
        var driver = LeverNotOnSale();

        driver.Send(id => new Undo(id));
        driver.Slice();

        var needed = Assert.IsType<CopyNeeded>(Assert.Single(driver.Events()));
        Assert.Equal(RejectionKeys.PartNotAvailable, needed.RefusalKey);
    }

    [Fact]
    public void A_copy_the_shop_sells_is_asked_without_a_refusal_key()
    {
        var driver = LeverToUndo(10_000);

        driver.Send(id => new Undo(id));
        driver.Slice();

        Assert.Null(Assert.IsType<CopyNeeded>(Assert.Single(driver.Events())).RefusalKey);
    }

    [Fact]
    public void A_missing_copy_of_a_balance_alone_is_not_a_refusal_key_the_view_follows_the_money()
    {
        var driver = LeverToUndo(0);

        driver.Send(id => new Undo(id));
        driver.Slice();

        Assert.Null(Assert.IsType<CopyNeeded>(Assert.Single(driver.Events())).RefusalKey);
    }
}
