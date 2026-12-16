using RetroComputer.Game.Logic;
using RetroComputer.Modding;

namespace RetroComputer.Game.Tests;

/// <summary>Buying from the Shop: parts into debt, better grades of equipment out of a positive balance only, once.</summary>
public sealed class ShopTests
{
    /// <summary>
    /// No unlock condition: two wires and the lever at its basic grade, which makes the lever's pro grade available,
    /// and pays 3.00.
    /// </summary>
    private static readonly TechData Opening = new(
        "test.opening", "test.tech.opening",
        unlockConditions: [],
        batch: [new(TestParts.Wire.Id, 2), new(TestParts.Lever.Id, 1)],
        money: new Money(300),
        grades: [new AvailableGrade(TestParts.Lever.Id, "pro")],
        source: "test/techs/opening.json");

    /// <summary>Unlocked once a wire is drawn: pays 20.00.</summary>
    private static readonly TechData Paying = new(
        "test.paying", "test.tech.paying",
        unlockConditions: [new PartPlaced(TestParts.Inverter.Id)],
        money: new Money(2000),
        source: "test/techs/paying.json");

    private static LoopDriver Driver(long cents, params TechData[] techs)
    {
        var career = new Career(new Money(cents));
        career.Inventory.Add(TestParts.Inverter.Id);
        return new LoopDriver(career, techs: TestTechs.Tree(techs.Length > 0 ? techs : [Opening]));
    }

    private static Rejected Refusal(LoopDriver driver, long command) =>
        Assert.Single(driver.Events().OfType<Rejected>(), rejected => rejected.CommandId == command);

    [Fact]
    public void Buying_puts_the_copies_in_the_inventory_and_takes_their_price_from_the_money()
    {
        var driver = Driver(1000);

        driver.Send(id => new Buy(id, TestParts.Wire.Id, null, 3));
        var snapshot = driver.Slice();

        Assert.Equal(5, snapshot.Career.Inventory[TestParts.Wire.Id]);
        Assert.Equal(new Money(1000 + 300 - 30), snapshot.Career.Money);
        Assert.DoesNotContain(driver.Events(), e => e is Rejected);
    }

    [Fact]
    public void A_part_no_unlocked_tech_makes_available_is_refused()
    {
        var driver = Driver(1000);

        var refused = driver.Send(id => new Buy(id, TestParts.High.Id, null, 1));
        var snapshot = driver.Slice();

        var rejected = Refusal(driver, refused);
        Assert.Equal(RejectionKeys.PartNotAvailable, rejected.MessageKey);
        Assert.Equal(EventArgument.Key("part", TestParts.High.NameKey), rejected.Argument("part"));
        Assert.False(snapshot.Career.Inventory.ContainsKey(TestParts.High.Id));
        Assert.Equal(new Money(1300), snapshot.Career.Money);
    }

    [Fact]
    public void The_money_goes_below_zero_for_parts()
    {
        var driver = Driver(0);

        driver.Send(id => new Buy(id, TestParts.Wire.Id, null, 40));
        var snapshot = driver.Slice();

        Assert.Equal(new Money(300 - 400), snapshot.Career.Money);
        Assert.Equal(42, snapshot.Career.Inventory[TestParts.Wire.Id]);
    }

    [Theory]
    [InlineData(-300)]
    [InlineData(-301)]
    public void A_better_grade_of_equipment_is_refused_on_a_balance_of_zero_or_less(long cents)
    {
        var driver = Driver(cents);

        var refused = driver.Send(id => new Buy(id, TestParts.Lever.Id, "pro", 1));
        var snapshot = driver.Slice();

        Assert.Equal(RejectionKeys.MoneyNotPositive, Refusal(driver, refused).MessageKey);
        Assert.Equal("basic", snapshot.Career.EquipmentGrades[TestParts.Lever.Id]);
        Assert.Equal(new Money(cents + 300), snapshot.Career.Money);
    }

    [Fact]
    public void A_better_grade_of_equipment_is_bought_on_a_positive_balance_once_and_the_career_keeps_it()
    {
        var driver = Driver(-299);

        driver.Send(id => new Buy(id, TestParts.Lever.Id, "pro", 1));
        var bought = driver.Slice();
        Assert.DoesNotContain(driver.Events(), e => e is Rejected);
        Assert.Equal("pro", bought.Career.EquipmentGrades[TestParts.Lever.Id]);
        Assert.Equal(new Money(1 - 900), bought.Career.Money);
        Assert.Equal(1, bought.Career.Inventory[TestParts.Lever.Id]);

        var again = driver.Send(id => new Buy(id, TestParts.Lever.Id, "pro", 1));
        var worse = driver.Send(id => new Buy(id, TestParts.Lever.Id, "basic", 1));
        driver.Slice();
        var events = driver.Events().OfType<Rejected>().ToList();
        // Once owned, the pro grade is sold as copies, into debt like any part; the basic grade no more.
        Assert.DoesNotContain(events, rejected => rejected.CommandId == again);
        Assert.Equal(RejectionKeys.GradeOwned, Assert.Single(events, rejected => rejected.CommandId == worse).MessageKey);

        // The copies the career owns are placed at the grade it bought from then on.
        var placed = driver.Send(id => new PlacePart(id, 9, TestParts.Lever.Id, "pro", default));
        var snapshot = driver.Slice();
        Assert.DoesNotContain(driver.Events(), e => e is Rejected rejected && rejected.CommandId == placed);
        Assert.Equal("pro", Assert.Single(snapshot.Topology.Parts).Part.Grade);
    }

    [Fact]
    public void The_copies_already_on_the_build_take_the_better_grade_bought_and_their_selector_opens_its_positions()
    {
        var driver = Driver(1000);
        var placed = driver.Send(id => new PlacePart(id, 9, TestParts.Lever.Id, "basic", default));
        driver.Slice();
        var closed = driver.Send(id => new SetControl(id, 9, "level", 2));
        driver.Slice();
        Assert.Equal(RejectionKeys.NoSuchControlValue, Refusal(driver, closed).MessageKey);

        driver.Send(id => new Buy(id, TestParts.Lever.Id, "pro", 1));
        var bought = driver.Slice();
        Assert.Equal("pro", Assert.Single(bought.Topology.Parts).Part.Grade);

        var open = driver.Send(id => new SetControl(id, 9, "level", 2));
        var snapshot = driver.Slice();
        Assert.DoesNotContain(driver.Events(), e => e is Rejected rejected && (rejected.CommandId == open || rejected.CommandId == placed));
        Assert.Equal([2, 0], Assert.Single(snapshot.Topology.Parts).ControlValues);
    }

    [Fact]
    public void A_better_grade_of_equipment_is_bought_one_at_a_time()
    {
        var driver = Driver(1000);

        var refused = driver.Send(id => new Buy(id, TestParts.Lever.Id, "pro", 2));
        driver.Slice();

        var rejected = Refusal(driver, refused);
        Assert.Equal(RejectionKeys.QuantityOutOfRange, rejected.MessageKey);
        Assert.Equal(EventArgument.Integer("max", 1), rejected.Argument("max"));
    }

    [Fact]
    public void A_grade_no_unlocked_tech_makes_available_is_refused()
    {
        var withoutPro = new TechData(
            "test.opening", "test.tech.opening", [], [new(TestParts.Lever.Id, 1)], source: "test/techs/opening.json");
        var driver = Driver(1000, withoutPro);

        var refused = driver.Send(id => new Buy(id, TestParts.Lever.Id, "pro", 1));
        driver.Slice();

        Assert.Equal(RejectionKeys.GradeNotAvailable, Refusal(driver, refused).MessageKey);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(Shop.MaxQuantity + 1)]
    public void A_quantity_out_of_range_is_refused(int quantity)
    {
        var driver = Driver(1000);

        var refused = driver.Send(id => new Buy(id, TestParts.Wire.Id, null, quantity));
        var snapshot = driver.Slice();

        Assert.Equal(RejectionKeys.QuantityOutOfRange, Refusal(driver, refused).MessageKey);
        Assert.Equal(2, snapshot.Career.Inventory[TestParts.Wire.Id]);
    }

    [Fact]
    public void A_tech_unlocked_in_debt_clears_the_debt_first()
    {
        var driver = Driver(0, Opening, Paying);
        driver.Send(id => new Buy(id, TestParts.Wire.Id, null, 100));
        Assert.Equal(new Money(300 - 1000), driver.Slice().Career.Money);

        driver.Send(id => new PlacePart(id, 5, TestParts.Inverter.Id, null, default));
        var snapshot = driver.Slice();

        Assert.Contains("test.paying", snapshot.Career.UnlockedTechs);
        Assert.Equal(new Money(-700 + 2000), snapshot.Career.Money);
    }

    [Fact]
    public void The_offers_are_the_parts_available_and_the_better_grades_of_equipment_not_owned()
    {
        var shop = new Shop(TestParts.Registry(), TestTechs.Tree(Opening));

        Assert.Empty(shop.Offers([], new Dictionary<string, string>()));
        Assert.Equal(
            [
                new ShopOffer(TestParts.Lever.Id, "basic", new Money(100), ShopOfferKind.Copies),
                new ShopOffer(TestParts.Lever.Id, "pro", new Money(900), ShopOfferKind.EquipmentGrade),
                new ShopOffer(TestParts.Wire.Id, null, new Money(10), ShopOfferKind.Copies),
            ],
            shop.Offers(["test.opening"], new Dictionary<string, string> { [TestParts.Lever.Id] = "basic" }));
        Assert.Equal(
            [
                new ShopOffer(TestParts.Lever.Id, "pro", new Money(900), ShopOfferKind.Copies),
                new ShopOffer(TestParts.Wire.Id, null, new Money(10), ShopOfferKind.Copies),
            ],
            shop.Offers(["test.opening"], new Dictionary<string, string> { [TestParts.Lever.Id] = "pro" }));
    }

    [Fact]
    public void A_tech_making_an_unknown_grade_available_does_not_load()
    {
        var broken = new TechData(
            "test.broken", "test.tech.broken", [], grades: [new AvailableGrade(TestParts.Lever.Id, "gold")], source: "broken.json");

        var exception = Assert.Throws<Mods.ModLoadException>(() => TestTechs.Tree(broken));

        Assert.Contains("gold", exception.Message, StringComparison.Ordinal);
    }
}
