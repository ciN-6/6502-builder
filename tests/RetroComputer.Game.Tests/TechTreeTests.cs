using RetroComputer.Game.Mods;
using RetroComputer.Modding;

namespace RetroComputer.Game.Tests;

/// <summary>The tech tree: its prerequisites, computed from the unlock conditions and checked when it is built.</summary>
public sealed class TechTreeTests
{
    [Fact]
    public void Prerequisites_follow_from_the_techs_the_unlock_conditions_name()
    {
        var tree = TestTechs.Tree(TestTechs.Start, TestTechs.HighAndLow, TestTechs.Validated, TestTechs.Recorded);

        Assert.Empty(tree.PrerequisitesOf("test.start"));
        Assert.Equal(["test.validated"], tree.PrerequisitesOf("test.high-and-low"));
        Assert.Empty(tree.PrerequisitesOf("test.validated"));
        Assert.Equal(["test.validated"], tree.PrerequisitesOf("test.recorded"));
    }

    [Fact]
    public void Techs_come_in_tree_order_each_after_its_prerequisites_otherwise_in_load_order()
    {
        var tree = TestTechs.Tree(TestTechs.Recorded, TestTechs.HighAndLow, TestTechs.Validated, TestTechs.Start);

        Assert.Equal(
            ["test.validated", "test.recorded", "test.high-and-low", "test.start"],
            tree.Techs.Select(tech => tech.Id));
    }

    [Fact]
    public void A_cycle_is_an_error_that_names_the_file()
    {
        var chicken = new TechData("test.chicken", "test.tech.chicken", [new SucceededTech("test.egg")],
            successConditions: [Counting], source: "mods/test/techs/chicken.json");
        var egg = new TechData("test.egg", "test.tech.egg", [new SucceededTech("test.chicken")],
            successConditions: [Counting], source: "mods/test/techs/egg.json");

        var error = Assert.Throws<ModLoadException>(() => TestTechs.Tree(chicken, egg));

        Assert.Contains("cycle", error.Message, StringComparison.Ordinal);
        Assert.True(error.File is "mods/test/techs/chicken.json" or "mods/test/techs/egg.json");
        Assert.StartsWith(error.File, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_tech_waiting_for_itself_is_a_cycle()
    {
        var self = new TechData("test.self", "test.tech.self", [new SucceededTech("test.self")],
            successConditions: [Counting], source: "self.json");

        Assert.Equal("self.json", Assert.Throws<ModLoadException>(() => TestTechs.Tree(self)).File);
    }

    [Theory]
    [InlineData("unknown-unlocked")]
    [InlineData("unknown-validation")]
    [InlineData("unknown-to-place")]
    public void An_unknown_id_is_an_error_that_names_the_file(string which)
    {
        var tech = which switch
        {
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
        var tree = TestTechs.Tree(TestTechs.Validated, TestTechs.Start);

        Assert.Equal(["test.validated", "test.start"], tree.Techs.Select(tech => tech.Id));
        Assert.True(tree.TryGet("test.start", out var start));
        Assert.Same(TestTechs.Start, start);
    }

    private static readonly SuccessCondition Counting = new("test.count", "work-units-per-second", 0);

    private static TechData Giver(string partId) =>
        new($"test.give-{partId}", "test.tech.give", [], unlockedParts: [new(partId, Sale: SaleMoment.Unlock)], source: "give.json");
}
