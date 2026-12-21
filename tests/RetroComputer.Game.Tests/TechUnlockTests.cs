using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Game.Tests;

/// <summary>Techs unlocking: at the start of a career, and when a part is placed on the main build.</summary>
public sealed class TechUnlockTests
{
    [Fact]
    public void A_tech_with_no_unlock_condition_is_unlocked_when_the_career_starts()
    {
        var driver = new LoopDriver(new Career(), techs: TestTechs.Tree(TestTechs.Start, TestTechs.HighAndLow));

        var snapshot = driver.Slice();

        Assert.Equal(["test.start"], snapshot.Career.UnlockedTechs);
        Assert.Equal(new Money(2000), snapshot.Career.Money);
        Assert.Equal(0, snapshot.Career.Copies(TestParts.Board.Id));
        Assert.Equal(0, snapshot.Career.Copies(TestParts.Wire.Id));
        var unlocked = Assert.IsType<TechUnlocked>(Assert.Single(driver.Events()));
        Assert.Equal(new TechUnlocked("test.start", "test.tech.start"), unlocked);
    }

    [Fact]
    public void A_new_career_has_an_empty_inventory()
    {
        Assert.Empty(new Career().Inventory.Copies);
    }

    [Fact]
    public void Unlocking_a_tech_pays_its_money_and_adds_no_copy_to_the_inventory()
    {
        var career = new Career();

        career.UnlockReadyTechs(TestTechs.Tree(TestTechs.Start));

        Assert.Equal(new Money(2000), career.Money);
        Assert.Empty(career.Inventory.Copies);
    }

    [Fact]
    public void A_part_placed_condition_is_filled_on_placement_and_stays_filled_once_the_part_is_removed()
    {
        var driver = new LoopDriver(techs: TestTechs.Tree(TestTechs.HighAndLow));
        var before = driver.Career.Money;

        driver.Send(id => new PlacePart(id, 1, TestParts.High.Id, null, default));
        driver.Send(id => new RemovePart(id, 1));
        var halfway = driver.Slice();
        Assert.Empty(halfway.Career.UnlockedTechs);
        Assert.Empty(driver.Events());

        driver.Send(id => new PlacePart(id, 2, TestParts.Low.Id, null, default));
        var after = driver.Slice();

        Assert.Equal(["test.high-and-low"], after.Career.UnlockedTechs);
        Assert.Equal(before.Cents + 500, after.Career.Money.Cents);
        Assert.Equal(driver.Career.Inventory.Count(TestParts.Inverter.Id), after.Career.Copies(TestParts.Inverter.Id));
        Assert.Equal(new Money(before.Cents + 500), after.Career.Money);
        Assert.Equal([new TechUnlocked("test.high-and-low", "test.tech.high-and-low")], driver.Events());
    }

    [Fact]
    public void A_wire_drawn_counts_as_a_part_placed()
    {
        var wired = new TechData("test.wired", "test.tech.wired", [new PartPlaced(TestParts.Wire.Id)], source: "wired.json");
        var driver = new LoopDriver(techs: TestTechs.Tree(wired));
        driver.Send(id => new PlacePart(id, LoopDriver.Board, TestParts.Board.Id, null, default));
        driver.Send(id => new AddWire(id, 2, TestParts.Wire.Id, null, LoopDriver.Hole("a1"), LoopDriver.Hole("b1")));

        Assert.Equal(["test.wired"], driver.Slice().Career.UnlockedTechs);
    }

    [Fact]
    public void A_part_placed_on_a_workbench_other_than_the_main_build_does_not_count()
    {
        var career = new Career();
        var techs = TestTechs.Tree(TestTechs.HighAndLow);
        var product = new Workbench();

        career.PartPlaced(product, TestParts.High.Id, techs);
        career.PartPlaced(product, TestParts.Low.Id, techs);
        Assert.Empty(career.UnlockReadyTechs(techs));

        career.PartPlaced(career.MainWorkbench, TestParts.High.Id, techs);
        career.PartPlaced(career.MainWorkbench, TestParts.Low.Id, techs);
        Assert.Equal([TestTechs.HighAndLow], career.UnlockReadyTechs(techs));
    }

    [Fact]
    public void The_money_a_tech_pays_clears_the_debt_first()
    {
        var career = new Career(new Money(-1500));

        career.UnlockReadyTechs(TestTechs.Tree(TestTechs.Start));

        Assert.Equal(new Money(500), career.Money);
    }

    [Fact]
    public void A_tech_unlocks_once_and_never_locks_again()
    {
        var career = new Career();
        var techs = TestTechs.Tree(TestTechs.Start);

        Assert.Single(career.UnlockReadyTechs(techs));
        Assert.Empty(career.UnlockReadyTechs(techs));
        Assert.Equal(0, career.Inventory.Count(TestParts.Board.Id));
        Assert.Equal(new Money(2000), career.Money);
    }

    [Fact]
    public void A_record_threshold_is_not_met_while_there_are_no_records()
    {
        var career = new Career();
        var techs = TestTechs.Tree(TestTechs.Validated, TestTechs.Recorded);
        career.PartPlaced(career.MainWorkbench, TestParts.Inverter.Id, techs);

        Assert.Equal([TestTechs.Validated], career.UnlockReadyTechs(techs));
        Assert.Empty(career.UnlockReadyTechs(techs));
    }

    [Fact]
    public void A_part_placed_once_its_tech_is_unlocked_changes_nothing()
    {
        var driver = new LoopDriver(techs: TestTechs.Tree(TestTechs.Validated));
        driver.Send(id => new PlacePart(id, 1, TestParts.Inverter.Id, null, default));
        driver.Send(id => new RemovePart(id, 1));
        driver.Send(id => new PlacePart(id, 2, TestParts.Inverter.Id, null, default));
        driver.Slice();

        Assert.Single(driver.Events().OfType<TechUnlocked>());
    }
}
