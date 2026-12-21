using RetroComputer.Game.Mods;
using RetroComputer.Modding;

namespace RetroComputer.Game.Tests;

/// <summary>The tech tree: its prerequisites, computed from the unlock conditions and checked when it is built.</summary>
public sealed class TechTreeTests
{
    [Fact]
    public void Prerequisites_follow_from_the_parts_placed_and_the_validations_the_thresholds_name()
    {
        var tree = TestTechs.Tree(TestTechs.Start, TestTechs.HighAndLow, TestTechs.Validated, TestTechs.Recorded, Giver(TestParts.High.Id), Giver(TestParts.Low.Id));

        Assert.Empty(tree.PrerequisitesOf("test.start"));
        Assert.Equal(["test.give-test.high", "test.give-test.low"], tree.PrerequisitesOf("test.high-and-low"));
        Assert.Equal(["test.high-and-low"], tree.PrerequisitesOf("test.validated"));
        Assert.Equal(["test.validated"], tree.PrerequisitesOf("test.recorded"));
    }

    [Fact]
    public void Techs_come_in_tree_order_each_after_its_prerequisites_otherwise_in_load_order()
    {
        var tree = TestTechs.Tree(TestTechs.Recorded, TestTechs.Validated, TestTechs.HighAndLow, Giver(TestParts.Low.Id), TestTechs.Start, Giver(TestParts.High.Id));

        Assert.Equal(
            ["test.give-test.high", "test.give-test.low", "test.high-and-low", "test.validated", "test.recorded", "test.start"],
            tree.Techs.Select(tech => tech.Id));
    }

    [Fact]
    public void A_cycle_is_an_error_that_names_the_file()
    {
        var chicken = new TechData("test.chicken", "test.tech.chicken", [new PartPlaced(TestParts.High.Id)],
            unlockedParts: [new(TestParts.Low.Id, Sale: SaleMoment.Unlock)], source: "mods/test/techs/chicken.json");
        var egg = new TechData("test.egg", "test.tech.egg", [new PartPlaced(TestParts.Low.Id)],
            unlockedParts: [new(TestParts.High.Id, Sale: SaleMoment.Unlock)], source: "mods/test/techs/egg.json");

        var error = Assert.Throws<ModLoadException>(() => TestTechs.Tree(chicken, egg));

        Assert.Contains("cycle", error.Message, StringComparison.Ordinal);
        Assert.True(error.File is "mods/test/techs/chicken.json" or "mods/test/techs/egg.json");
        Assert.StartsWith(error.File, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_tech_placing_a_part_only_it_gives_is_a_cycle()
    {
        var self = new TechData("test.self", "test.tech.self", [new PartPlaced(TestParts.High.Id)],
            unlockedParts: [new(TestParts.High.Id, Sale: SaleMoment.Unlock)], source: "self.json");

        Assert.Equal("self.json", Assert.Throws<ModLoadException>(() => TestTechs.Tree(self)).File);
    }

    [Fact]
    public void A_part_placed_needs_the_techs_that_put_it_on_sale_at_unlock_and_not_those_that_do_at_completion()
    {
        var atUnlock = new TechData("test.at-unlock", "test.tech.at-unlock", [],
            unlockedParts: [new(TestParts.High.Id, Sale: SaleMoment.Unlock)], source: "unlock.json");
        var atCompletion = new TechData("test.at-completion", "test.tech.at-completion", [],
            unlockedParts: [new(TestParts.High.Id, Sale: SaleMoment.Completion)], source: "completion.json");
        var placing = new TechData("test.placing", "test.tech.placing", [new PartPlaced(TestParts.High.Id)], source: "placing.json");

        var tree = TestTechs.Tree(atUnlock, atCompletion, placing);

        Assert.Equal(["test.at-unlock"], tree.PrerequisitesOf("test.placing"));
    }

    [Theory]
    [InlineData("unknown-placed")]
    [InlineData("unknown-unlocked")]
    [InlineData("unknown-validation")]
    [InlineData("unknown-to-place")]
    public void An_unknown_id_is_an_error_that_names_the_file(string which)
    {
        var tech = which switch
        {
            "unknown-placed" => new TechData("test.bad", "test.tech.bad", [new PartPlaced("test.nothing")], source: "bad.json"),
            "unknown-unlocked" => new TechData("test.bad", "test.tech.bad", [], unlockedParts: [new("test.nothing", Sale: SaleMoment.Unlock)], source: "bad.json"),
            "unknown-to-place" => new TechData("test.bad", "test.tech.bad", [], partsToPlace: [new("test.nothing", 1)], source: "bad.json"),
            _ => new TechData("test.bad", "test.tech.bad", [new SucceededTech("test.nothing")], source: "bad.json"),
        };

        var error = Assert.Throws<ModLoadException>(() => TestTechs.Tree(TestTechs.Start, tech));

        Assert.Equal("bad.json", error.File);
        Assert.Contains("test.nothing", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Techs_keep_the_order_they_were_given()
    {
        var tree = TestTechs.Tree(TestTechs.HighAndLow, TestTechs.Start);

        Assert.Equal(["test.high-and-low", "test.start"], tree.Techs.Select(tech => tech.Id));
        Assert.True(tree.TryGet("test.start", out var start));
        Assert.Same(TestTechs.Start, start);
    }

    private static TechData Giver(string partId) =>
        new($"test.give-{partId}", "test.tech.give", [], unlockedParts: [new(partId, Sale: SaleMoment.Unlock)], source: "give.json");
}
