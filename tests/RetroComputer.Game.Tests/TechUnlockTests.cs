using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Game.Tests;

/// <summary>Techs unlocking: at the start of a career, and when a tech they wait for has succeeded.</summary>
public sealed class TechUnlockTests
{
    [Fact]
    public void A_tech_with_no_unlock_condition_is_unlocked_when_the_career_starts()
    {
        var driver = new LoopDriver(new Career(), techs: TestTechs.Tree(TestTechs.Start, TestTechs.Validated, TestTechs.HighAndLow));

        var snapshot = driver.Slice();

        Assert.Equal(["test.start", "test.validated"], snapshot.Career.UnlockedTechs);
        Assert.Equal(new Money(2000), snapshot.Career.Money);
        Assert.Equal(0, snapshot.Career.Copies(TestParts.Board.Id));
        Assert.Equal(0, snapshot.Career.Copies(TestParts.Wire.Id));
        Assert.Equal(
            [new TechUnlocked("test.start", "test.tech.start"), new TechUnlocked("test.validated", "test.tech.validated")],
            driver.Events());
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
    public void Placing_a_part_or_drawing_a_wire_unlocks_nothing()
    {
        var driver = new LoopDriver(techs: TestTechs.Tree(TestTechs.Validated, TestTechs.HighAndLow));
        driver.Slice();
        driver.Events();
        var before = driver.Career.Money;

        driver.Send(id => new PlacePart(id, LoopDriver.Board, TestParts.Board.Id, null, default));
        driver.Send(id => new PlacePart(id, 2, TestParts.High.Id, null, default));
        driver.Send(id => new PlacePart(id, 3, TestParts.Low.Id, null, default));
        driver.Send(id => new AddWire(id, 4, TestParts.Wire.Id, null, LoopDriver.Hole("a1"), LoopDriver.Hole("b1")));
        var after = driver.Slice();

        Assert.Equal(["test.validated"], after.Career.UnlockedTechs);
        Assert.Equal(before, after.Career.Money);
        Assert.DoesNotContain(driver.Events(), each => each is TechUnlocked);
    }

    [Fact]
    public void A_tech_waiting_for_another_to_succeed_unlocks_once_it_has()
    {
        var career = new Career();
        var techs = TestTechs.Tree(TestTechs.Validated, TestTechs.HighAndLow);
        Assert.Equal([TestTechs.Validated], career.UnlockReadyTechs(techs));
        Assert.Empty(career.UnlockReadyTechs(techs));

        career.MeetCondition(TestTechs.Validated, TestTechs.Validated.SuccessConditions[0], [new("work-units-per-second", 1)]);

        Assert.Equal([TestTechs.HighAndLow], career.UnlockReadyTechs(techs));
        Assert.Equal(new Money(500), career.Money);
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

        Assert.Equal([TestTechs.Validated], career.UnlockReadyTechs(techs));
        Assert.Empty(career.UnlockReadyTechs(techs));
    }
}
