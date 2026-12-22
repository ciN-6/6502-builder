using System.Collections.Immutable;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;

namespace RetroComputer.Game.Tests;

/// <summary>The parts the player knows: put on sale by a tech of the career, in one of its builds or its inventory; every part in the Sandbox.</summary>
public sealed class KnownPartsTests
{
    private static readonly TechData Opening = new(
        "test.opening", "test.tech.opening", unlockConditions: [], successConditions: [new SuccessCondition("test.opening.validation", "work-units-per-second", 0)], unlockedParts: [new(TestParts.Wire.Id, null, SaleMoment.Unlock), new(TestParts.Board.Id, null, SaleMoment.Unlock)],
        source: "test/techs/opening.json");

    private static readonly TechData Later = new(
        "test.later", "test.tech.later", unlockConditions: [new SucceededTech("test.opening")], unlockedParts: [new(TestParts.Inverter.Id, null, SaleMoment.Unlock)],
        source: "test/techs/later.json");

    private static readonly KnownParts Known = new(TestParts.Registry(), TestTechs.Tree(Opening, Later));

    private static CareerSummary Career(string[] unlocked, params PartAtGrade[] inInventory) => new(
        1, default,
        ImmutableSortedDictionary.CreateRange(inInventory.Select(part => KeyValuePair.Create(part, 1))),
        ImmutableSortedSet.CreateRange(StringComparer.Ordinal, unlocked));

    [Fact]
    public void A_career_that_unlocked_nothing_knows_no_part()
    {
        Assert.Empty(Known.Of(Career([]), []));
    }

    [Fact]
    public void The_parts_a_tech_put_on_sale_are_known_once_it_is_unlocked_in_the_order_of_their_ids()
    {
        Assert.Equal([TestParts.Board.Id, TestParts.Wire.Id], Known.Of(Career([Opening.Id]), []));
    }

    [Fact]
    public void A_tech_still_locked_puts_nothing_on_sale()
    {
        Assert.DoesNotContain(TestParts.Inverter.Id, Known.Of(Career([Opening.Id]), []));
        Assert.Contains(TestParts.Inverter.Id, Known.Of(Career([Opening.Id, Later.Id]), []));
    }

    [Fact]
    public void A_part_in_a_build_is_known_without_any_sale()
    {
        Assert.Equal([TestParts.Noise.Id], Known.Of(Career([]), [TestParts.Noise.Id]));
    }

    [Fact]
    public void A_part_in_the_inventory_is_known_at_any_grade_without_any_sale()
    {
        Assert.Equal([TestParts.Lever.Id], Known.Of(Career([], new PartAtGrade(TestParts.Lever.Id, "pro")), []));
    }

    [Fact]
    public void A_part_known_in_several_ways_is_listed_once()
    {
        var parts = Known.Of(Career([Opening.Id], new PartAtGrade(TestParts.Wire.Id, null)), [TestParts.Wire.Id, TestParts.Wire.Id]);

        Assert.Equal([TestParts.Board.Id, TestParts.Wire.Id], parts);
    }

    [Fact]
    public void A_part_no_mod_gives_any_more_is_not_offered_wherever_it_was_met()
    {
        var parts = Known.Of(Career([Opening.Id], new PartAtGrade("gone.part", null)), ["gone.other"]);

        Assert.DoesNotContain(parts, id => id.StartsWith("gone.", StringComparison.Ordinal));
    }

    [Fact]
    public void Every_part_is_known_in_the_Sandbox()
    {
        var registry = TestParts.Registry();

        var parts = Known.Of(Career([]), [], sandbox: true);

        Assert.Equal(registry.Parts.Select(part => part.Data.Id).Order(StringComparer.Ordinal), parts);
    }
}
