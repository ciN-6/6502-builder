using RetroComputer.Game.Logic;
using RetroComputer.Modding;

namespace RetroComputer.Game.Tests;

/// <summary>
/// The Instruction panel's purchase of what the main build lacks of a tech's parts to place: the count asked, less the copies
/// on the main build and those in the inventory at any grade, bought at the lowest grade on sale, all or nothing.
/// </summary>
public sealed class BuyMissingPartsTests
{
    private const string Tech = "test.needs";

    /// <summary>Puts a wire and the lever on sale at both its grades, and asks for 3 wires and 2 levers.</summary>
    private static readonly TechData Needs = new(
        Tech, "test.tech.needs", unlockConditions: [], money: default,
        successConditions: [new SuccessCondition("test.needs.validation", "work-units-per-second", 0)],
        unlockedParts:
        [
            new(TestParts.Wire.Id, Sale: SaleMoment.Unlock), new(TestParts.Lever.Id, Sale: SaleMoment.Unlock),
            new(TestParts.Lever.Id, "pro", SaleMoment.Unlock),
        ],
        partsToPlace: [new(TestParts.Wire.Id, 3), new(TestParts.Lever.Id, 2)],
        source: "test/techs/needs.json");

    private static LoopDriver Driver(long cents, TechData? tech = null)
    {
        tech ??= Needs;
        var career = new Career(new Money(cents));
        career.RestoreUnlocked(tech.Id);
        return new LoopDriver(career, techs: TestTechs.Tree(tech));
    }

    private static Rejected Refusal(LoopDriver driver, long command) =>
        Assert.Single(driver.Events().OfType<Rejected>(), rejected => rejected.CommandId == command);

    [Fact]
    public void Buys_the_whole_count_at_the_lowest_grade_on_sale_and_takes_its_price()
    {
        var driver = Driver(1000);

        driver.Send(id => new BuyMissingParts(id, Tech));
        var snapshot = driver.Slice();

        Assert.DoesNotContain(driver.Events(), e => e is Rejected);
        Assert.Equal(3, snapshot.Career.Copies(TestParts.Wire.Id));
        Assert.Equal(2, snapshot.Career.Copies(TestParts.Lever.Id, "basic"));
        Assert.Equal(0, snapshot.Career.Copies(TestParts.Lever.Id, "pro"));
        Assert.Equal(new Money(1000 - (3 * 10) - (2 * 100)), snapshot.Career.Money);
    }

    [Fact]
    public void Deducts_the_main_build_and_the_inventory_at_any_grade()
    {
        var driver = Driver(1000);
        driver.Career.Inventory.Add(TestParts.Wire.Id, count: 2);
        driver.Career.Inventory.Add(TestParts.Lever.Id, "basic");
        driver.Career.Inventory.Add(TestParts.Lever.Id, "pro");
        driver.Send(id => new PlacePart(id, 9, TestParts.Wire.Id, null, default));
        driver.Slice();

        driver.Send(id => new BuyMissingParts(id, Tech));
        var snapshot = driver.Slice();

        // Wires: 3 asked, 1 on the build, 1 in the inventory: 1 bought. Levers: 2 asked, both in the inventory: none bought.
        Assert.DoesNotContain(driver.Events(), e => e is Rejected);
        Assert.Equal(2, snapshot.Career.Copies(TestParts.Wire.Id));
        Assert.Equal(1, snapshot.Career.Copies(TestParts.Lever.Id, "basic"));
        Assert.Equal(1, snapshot.Career.Copies(TestParts.Lever.Id, "pro"));
        Assert.Equal(new Money(990), snapshot.Career.Money);
    }

    [Fact]
    public void A_second_purchase_buys_nothing()
    {
        var driver = Driver(1000);
        driver.Send(id => new BuyMissingParts(id, Tech));
        var first = driver.Slice();

        driver.Send(id => new BuyMissingParts(id, Tech));
        var second = driver.Slice();

        Assert.DoesNotContain(driver.Events(), e => e is Rejected);
        Assert.Equal(first.Career.Money, second.Career.Money);
        Assert.Equal(first.Career.Inventory, second.Career.Inventory);
    }

    [Fact]
    public void The_money_may_go_into_debt()
    {
        var driver = Driver(0);

        driver.Send(id => new BuyMissingParts(id, Tech));
        var snapshot = driver.Slice();

        Assert.DoesNotContain(driver.Events(), e => e is Rejected);
        Assert.Equal(new Money(-230), snapshot.Career.Money);
        Assert.Equal(3, snapshot.Career.Copies(TestParts.Wire.Id));
    }

    [Fact]
    public void A_refused_part_leaves_everything_as_it_was_and_says_why()
    {
        // The wire is on sale, the inverter is not: the wires bought first are put back with their price.
        var tech = new TechData(
            Tech, "test.tech.needs", unlockConditions: [], money: default,
            unlockedParts: [new(TestParts.Wire.Id, Sale: SaleMoment.Unlock)],
            partsToPlace: [new(TestParts.Wire.Id, 3), new(TestParts.Inverter.Id, 1)],
            source: "test/techs/needs.json");
        var driver = Driver(1000, tech);

        var refused = driver.Send(id => new BuyMissingParts(id, Tech));
        var snapshot = driver.Slice();

        var rejected = Refusal(driver, refused);
        Assert.Equal(RejectionKeys.PartNotAvailable, rejected.MessageKey);
        Assert.Equal(EventArgument.Key("part", TestParts.Inverter.NameKey), rejected.Argument("part"));
        Assert.Equal(0, snapshot.Career.Copies(TestParts.Wire.Id));
        Assert.Equal(new Money(1000), snapshot.Career.Money);
    }

    [Fact]
    public void A_tech_the_game_does_not_know_is_refused()
    {
        var driver = Driver(1000);

        var refused = driver.Send(id => new BuyMissingParts(id, "test.unknown"));
        driver.Slice();

        Assert.Equal(RejectionKeys.NoSuchTech, Refusal(driver, refused).MessageKey);
    }
}
