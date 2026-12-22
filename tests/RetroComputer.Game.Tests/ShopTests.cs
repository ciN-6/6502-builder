using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Game.Tests;

/// <summary>Buying from the Shop: copies at a grade, which they keep; parts into debt, better grades of equipment out of a positive balance only.</summary>
public sealed class ShopTests
{
    /// <summary>
    /// No unlock condition: two wires and the lever at its basic grade, and pays 3.00. It unlocks the lever's pro grade,
    /// once a tech follows it (<see cref="TestTechs.Follower"/>).
    /// </summary>
    private static readonly TechData Opening = new(
        "test.opening", "test.tech.opening",
        unlockConditions: [],
                money: new Money(300),
        successConditions: [new SuccessCondition("test.opening.validation", "work-units-per-second", 0)],
        unlockedParts: [new UnlockedPart(TestParts.Lever.Id, "pro"), new UnlockedPart(TestParts.Wire.Id, Sale: SaleMoment.Unlock), new UnlockedPart(TestParts.Lever.Id, Sale: SaleMoment.Unlock)],
        source: "test/techs/opening.json");

    /// <summary>Unlocked once <see cref="Opening"/> has succeeded: pays 20.00.</summary>
    private static readonly TechData Paying = new(
        "test.paying", "test.tech.paying",
        unlockConditions: [new SucceededTech("test.opening")],
        money: new Money(2000),
        source: "test/techs/paying.json");

    private static LoopDriver Driver(long cents, params TechData[] techs)
    {
        var career = new Career(new Money(cents));
        career.Inventory.Add(TestParts.Inverter.Id);
        if (techs.Length == 0 || techs.Contains(Opening))
        {
            career.Inventory.Add(TestParts.Wire.Id, count: 2);
            career.Inventory.Add(TestParts.Lever.Id, "basic");
        }
        TechData[] all = techs.Length > 0 ? techs : [Opening];
        if (all.Contains(Opening))
        {
            // Unlocking the follower completes Opening.
            var follower = TestTechs.Follower(Opening);
            all = [.. all, follower];
            career.RestoreUnlocked(follower.Id);
        }
        return new LoopDriver(career, techs: TestTechs.Tree(all));
    }

    private static Rejected Refusal(LoopDriver driver, long command) =>
        Assert.Single(driver.Events().OfType<Rejected>(), rejected => rejected.CommandId == command);

    [Fact]
    public void Buying_puts_the_copies_in_the_inventory_and_takes_their_price_from_the_money()
    {
        var driver = Driver(1000);

        driver.Send(id => new Buy(id, TestParts.Wire.Id, null, 3));
        var snapshot = driver.Slice();

        Assert.Equal(5, snapshot.Career.Copies(TestParts.Wire.Id));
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
        Assert.False(snapshot.Career.Copies(TestParts.High.Id) > 0);
        Assert.Equal(new Money(1300), snapshot.Career.Money);
    }

    [Fact]
    public void The_money_goes_below_zero_for_parts()
    {
        var driver = Driver(0);

        driver.Send(id => new Buy(id, TestParts.Wire.Id, null, 40));
        var snapshot = driver.Slice();

        Assert.Equal(new Money(300 - 400), snapshot.Career.Money);
        Assert.Equal(42, snapshot.Career.Copies(TestParts.Wire.Id));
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
        Assert.Equal(0, snapshot.Career.Copies(TestParts.Lever.Id, "pro"));
        Assert.Equal(new Money(cents + 300), snapshot.Career.Money);
    }

    [Fact]
    public void A_better_grade_of_equipment_bought_on_a_positive_balance_is_one_more_copy_at_that_grade()
    {
        var driver = Driver(-299);

        driver.Send(id => new Buy(id, TestParts.Lever.Id, "pro", 1));
        var bought = driver.Slice();
        Assert.DoesNotContain(driver.Events(), e => e is Rejected);
        Assert.Equal(new Money(1 - 900), bought.Career.Money);
        Assert.Equal(1, bought.Career.Copies(TestParts.Lever.Id, "pro"));
        Assert.Equal(1, bought.Career.Copies(TestParts.Lever.Id, "basic"));

        // In debt, the basic grade is still sold as copies; the pro grade no more until the balance is positive.
        var basic = driver.Send(id => new Buy(id, TestParts.Lever.Id, "basic", 2));
        var pro = driver.Send(id => new Buy(id, TestParts.Lever.Id, "pro", 1));
        var snapshot = driver.Slice();
        var events = driver.Events().OfType<Rejected>().ToList();
        Assert.DoesNotContain(events, rejected => rejected.CommandId == basic);
        Assert.Equal(RejectionKeys.MoneyNotPositive, Assert.Single(events, rejected => rejected.CommandId == pro).MessageKey);
        Assert.Equal(3, snapshot.Career.Copies(TestParts.Lever.Id, "basic"));
        Assert.Equal(1, snapshot.Career.Copies(TestParts.Lever.Id, "pro"));
    }

    [Fact]
    public void Each_copy_is_placed_at_its_grade_and_goes_back_to_it_when_removed()
    {
        var driver = Driver(1000);
        driver.Send(id => new Buy(id, TestParts.Lever.Id, "pro", 1));
        driver.Send(id => new PlacePart(id, 9, TestParts.Lever.Id, "pro", default));
        driver.Send(id => new PlacePart(id, 10, TestParts.Lever.Id, "basic", new WorkbenchPoint(1000, 0)));
        var placed = driver.Slice();
        Assert.DoesNotContain(driver.Events(), e => e is Rejected);
        Assert.Equal(["pro", "basic"], placed.Topology.Parts.Select(part => part.Part.Grade));
        Assert.Equal(0, placed.Career.Copies(TestParts.Lever.Id));

        // No copy is left at either grade.
        var refused = driver.Send(id => new PlacePart(id, 11, TestParts.Lever.Id, "pro", new WorkbenchPoint(2000, 0)));
        driver.Slice();
        Assert.Equal(RejectionKeys.NotInInventory, Refusal(driver, refused).MessageKey);

        driver.Send(id => new RemovePart(id, 9));
        var removed = driver.Slice();
        Assert.Equal(1, removed.Career.Copies(TestParts.Lever.Id, "pro"));
        Assert.Equal(0, removed.Career.Copies(TestParts.Lever.Id, "basic"));
    }

    [Fact]
    public void A_better_grade_bought_leaves_the_copies_already_on_the_build_at_their_grade()
    {
        var driver = Driver(1000);
        driver.Send(id => new PlacePart(id, 9, TestParts.Lever.Id, "basic", default));
        driver.Slice();

        driver.Send(id => new Buy(id, TestParts.Lever.Id, "pro", 1));
        var bought = driver.Slice();

        Assert.DoesNotContain(driver.Events(), e => e is Rejected);
        Assert.Equal("basic", Assert.Single(bought.Topology.Parts).Part.Grade);
        Assert.Equal(1, bought.Career.Copies(TestParts.Lever.Id, "pro"));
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
    public void A_grade_no_completed_tech_unlocks_is_refused()
    {
        var withoutPro = new TechData(
            "test.opening", "test.tech.opening", [], unlockedParts: [new UnlockedPart(TestParts.Lever.Id, Sale: SaleMoment.Unlock)], source: "test/techs/opening.json");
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
        Assert.Equal(2, snapshot.Career.Copies(TestParts.Wire.Id));
    }

    [Fact]
    public void A_tech_unlocked_in_debt_clears_the_debt_first()
    {
        var techs = TestTechs.Tree(Opening, Paying);
        var career = new Career(new Money(-700));
        career.RestoreUnlocked(Opening.Id);
        Assert.Empty(career.UnlockReadyTechs(techs));

        career.MeetCondition(Opening, Opening.SuccessConditions[0], [new("work-units-per-second", 1)]);
        var unlocked = career.UnlockReadyTechs(techs);

        Assert.Equal([Paying], unlocked);
        Assert.Equal(new Money(-700 + 2000), career.Money);
    }

    [Fact]
    public void The_offers_are_each_part_of_an_unlocked_batch_at_its_lowest_grade()
    {
        var shop = new Shop(TestParts.Registry(), TestTechs.Tree(Opening));

        Assert.Empty(shop.Offers([]));
        Assert.Equal(
            [
                new ShopOffer(TestParts.Lever.Id, "basic", new Money(100), ShopOfferKind.Copies),
                new ShopOffer(TestParts.Wire.Id, "standard", new Money(10), ShopOfferKind.Copies),
            ],
            shop.Offers(["test.opening"]));
    }

    /// <summary>Lists the wire and, at its grade, the lever, but hands out nothing.</summary>
    private static readonly TechData Listing = new(
        "test.listing", "test.tech.listing", [],
        successConditions: [new SuccessCondition("test.listing.validation", "work-units-per-second", 0)],
        unlockedParts: [new UnlockedPart(TestParts.Wire.Id), new UnlockedPart(TestParts.Lever.Id, "pro")],
        source: "test/techs/listing.json");

    private static Shop ShopOf(params TechData[] techs) => new(TestParts.Registry(), TestTechs.Tree(techs));

    [Fact]
    public void Parts_a_tech_unlocks_are_not_on_sale_until_the_tech_is_completed()
    {
        var shop = ShopOf(Listing, TestTechs.Follower(Listing));

        Assert.Empty(shop.Offers(["test.listing"]));
    }

    [Fact]
    public void Parts_a_tech_unlocks_go_on_sale_once_a_tech_that_follows_it_has_unlocked_each_at_its_grade_or_the_lowest()
    {
        var follower = TestTechs.Follower(Listing);
        var shop = ShopOf(Listing, follower);

        Assert.Equal(
            [
                new ShopOffer(TestParts.Lever.Id, "pro", new Money(900), ShopOfferKind.EquipmentGrade),
                new ShopOffer(TestParts.Wire.Id, "standard", new Money(10), ShopOfferKind.Copies),
            ],
            shop.Offers(["test.listing", follower.Id]));
    }

    [Fact]
    public void A_completed_tech_that_is_not_unlocked_itself_still_sells_what_it_unlocks()
    {
        var follower = TestTechs.Follower(Listing);
        var shop = ShopOf(Listing, follower);

        // Only the follower is unlocked: the tech it follows is completed all the same.
        Assert.Equal(2, shop.Offers([follower.Id]).Count);
    }

    [Fact]
    public void A_tech_is_completed_through_a_chain_of_techs_that_follow_it()
    {
        var middle = new TechData(
            "test.middle", "test.tech.middle",
            unlockConditions: [new SucceededTech(Listing.Id)],
            successConditions: [new SuccessCondition("test.middle.validation", "work-units-per-second", 0)],
            unlockedParts: [new UnlockedPart(TestParts.Inverter.Id)],
            source: "test/techs/middle.json");
        var last = TestTechs.Follower(middle);
        var shop = ShopOf(Listing, middle, last);

        // Only the last tech of the chain is unlocked: the two before it are completed.
        var partIds = shop.Offers([last.Id]).Select(offer => offer.PartId);

        Assert.Equal([TestParts.Inverter.Id, TestParts.Lever.Id, TestParts.Wire.Id], partIds.Order(StringComparer.Ordinal));
    }

    /// <summary>Puts the wire on sale as soon as it unlocks, the lever's pro grade once it is completed.</summary>
    private static readonly TechData Mixed = new(
        "test.mixed", "test.tech.mixed", [],
        successConditions: [new SuccessCondition("test.mixed.validation", "work-units-per-second", 0)],
        unlockedParts:
        [
            new UnlockedPart(TestParts.Wire.Id, Sale: SaleMoment.Unlock),
            new UnlockedPart(TestParts.Lever.Id, Sale: SaleMoment.Unlock),
            new UnlockedPart(TestParts.Lever.Id, "pro", SaleMoment.Completion),
        ],
        source: "test/techs/mixed.json");

    [Fact]
    public void A_part_on_sale_at_unlock_is_sold_as_soon_as_the_tech_is_unlocked_at_its_lowest_grade_and_one_on_sale_at_completion_is_not()
    {
        var shop = ShopOf(Mixed, TestTechs.Follower(Mixed));

        Assert.Equal(
            [
                new ShopOffer(TestParts.Lever.Id, "basic", new Money(100), ShopOfferKind.Copies),
                new ShopOffer(TestParts.Wire.Id, "standard", new Money(10), ShopOfferKind.Copies),
            ],
            shop.Offers([Mixed.Id]));
    }

    [Fact]
    public void A_part_on_sale_at_completion_is_sold_once_the_tech_is_completed()
    {
        var follower = TestTechs.Follower(Mixed);
        var shop = ShopOf(Mixed, follower);

        Assert.Contains(
            new ShopOffer(TestParts.Lever.Id, "pro", new Money(900), ShopOfferKind.EquipmentGrade),
            shop.Offers([Mixed.Id, follower.Id]));
    }

    [Fact]
    public void A_part_on_sale_at_unlock_is_bought_in_the_shop_once_the_tech_is_unlocked_and_not_before()
    {
        var career = new Career(new Money(1000));
        var techs = TestTechs.Tree(Mixed);
        var driver = new LoopDriver(career, techs: techs);

        driver.Send(id => new Buy(id, TestParts.Wire.Id, null, 3));
        var bought = driver.Slice();
        var refused = driver.Send(id => new Buy(id, TestParts.Lever.Id, "pro", 1));
        driver.Slice();

        Assert.Equal(3, bought.Career.Copies(TestParts.Wire.Id));
        Assert.Equal(RejectionKeys.GradeNotAvailable, Refusal(driver, refused).MessageKey);
    }

    [Fact]
    public void A_part_without_grades_is_sold_at_its_implicit_standard_grade_which_buying_may_leave_unnamed()
    {
        var driver = Driver(1000);

        driver.Send(id => new Buy(id, TestParts.Wire.Id, "standard", 1));
        driver.Send(id => new Buy(id, TestParts.Wire.Id, null, 1));
        var snapshot = driver.Slice();

        Assert.DoesNotContain(driver.Events(), e => e is Rejected);
        Assert.Equal(4, snapshot.Career.Copies(TestParts.Wire.Id, "standard"));
    }

    [Fact]
    public void A_part_handed_out_in_a_batch_stays_on_sale_at_its_lowest_grade_whether_or_not_its_tech_completes()
    {
        var shop = ShopOf(Opening);

        Assert.Contains(new ShopOffer(TestParts.Lever.Id, "basic", new Money(100), ShopOfferKind.Copies), shop.Offers(["test.opening"]));
    }

    [Fact]
    public void A_grade_unlocked_without_its_lowest_leaves_the_lowest_off_sale()
    {
        var tech = new TechData(
            "test.pro-only", "test.tech.pro-only", [], successConditions: [new SuccessCondition("test.pro-only.validation", "work-units-per-second", 0)],
            unlockedParts: [new UnlockedPart(TestParts.Lever.Id, "pro")], source: "pro-only.json");
        var career = new Career(new Money(10_000));
        var follower = TestTechs.Follower(tech);
        career.RestoreUnlocked(follower.Id);
        var driver = new LoopDriver(career, techs: TestTechs.Tree(tech, follower));

        var basic = driver.Send(id => new Buy(id, TestParts.Lever.Id, "basic", 1));
        var pro = driver.Send(id => new Buy(id, TestParts.Lever.Id, "pro", 1));
        driver.Slice();

        Assert.Equal(RejectionKeys.GradeNotAvailable, Refusal(driver, basic).MessageKey);
        Assert.DoesNotContain(driver.Events(), e => e is Rejected { CommandId: var c } && c == pro);
    }

    [Fact]
    public void A_tech_unlocking_an_unknown_grade_does_not_load()
    {
        var broken = new TechData(
            "test.broken", "test.tech.broken", [], unlockedParts: [new UnlockedPart(TestParts.Lever.Id, "gold")], source: "broken.json");

        var exception = Assert.Throws<Mods.ModLoadException>(() => TestTechs.Tree(broken));

        Assert.Contains("gold", exception.Message, StringComparison.Ordinal);
    }
}
