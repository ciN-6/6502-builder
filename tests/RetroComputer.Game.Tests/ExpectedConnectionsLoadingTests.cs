using RetroComputer.Game.Mods;
using RetroComputer.Modding;

namespace RetroComputer.Game.Tests;

/// <summary>Expected connections in a mod's <c>techs/*.json</c>: read, and checked against the parts the mods load.</summary>
public sealed class ExpectedConnectionsLoadingTests
{
    private const string Rails = """ "rails": { "plus": "m.power/1", "minus": "m.power/2" } """;

    private static TestMods ModWithParts()
    {
        var mods = new TestMods();
        mods.Mod("m");
        mods.Write("m", "parts/chip.json", """
            { "id": "m.chip", "nameKey": "m.chip", "price": 1, "package": { "kind": "module", "pins": 3 },
              "pins": [ { "name": "A", "kind": "input" }, { "name": "B", "kind": "input" }, { "name": "C", "kind": "input" } ] }
            """);
        mods.Write("m", "parts/power.json", """
            { "id": "m.power", "nameKey": "m.power", "price": 1, "package": { "kind": "module", "pins": 2 },
              "pins": [ { "name": "P", "kind": "push-pull" }, { "name": "M", "kind": "push-pull" } ] }
            """);
        mods.Write("m", "parts/res.json", """
            { "id": "m.res", "nameKey": "m.res", "price": 1, "package": { "kind": "module", "pins": 1 },
              "pins": [ { "name": "A", "kind": "passive" } ] }
            """);
        return mods;
    }

    private static string Tech(string expected) =>
        $$"""{ "id": "m.start", "nameKey": "m.tech.start", "expectedConnections": { {{expected}} } }""";

    [Fact]
    public void A_tech_file_declares_rails_pins_links_alternatives_and_a_through_part()
    {
        using var mods = ModWithParts();
        mods.Write("m", "techs/start.json", Tech($$"""
            {{Rails}},
            "pins": [
              { "pin": "m.chip/1", "all": [ { "to": ["+"] } ] },
              { "pin": "m.chip/2", "all": [ { "to": ["+"], "through": "m.res" }, { "to": ["-", "m.chip/3"] } ] }
            ]
            """));

        var tech = Assert.Single(ModLoader.Load(mods.Path).Techs.Techs);

        var expected = Assert.IsType<ExpectedConnections>(tech.ExpectedConnections);
        Assert.Equal(new PinRef("m.power", 1), expected.Plus);
        Assert.Equal(new PinRef("m.power", 2), expected.Minus);
        Assert.Equal([new PinRef("m.chip", 1), new PinRef("m.chip", 2)], expected.Pins.Select(pin => pin.Pin));
        Assert.True(expected.TryGetPin(new PinRef("m.chip", 2), out var second));
        Assert.Equal("m.res", second.All[0].Through);
        Assert.Equal([ConnectionTarget.Plus], second.All[0].To);
        Assert.Equal([ConnectionTarget.Minus, ConnectionTarget.Of(new PinRef("m.chip", 3))], second.All[1].To);
        Assert.Null(second.All[1].Through);
    }

    [Fact]
    public void A_tech_without_expected_connections_has_none()
    {
        using var mods = ModWithParts();
        mods.Write("m", "techs/start.json", """{ "id": "m.start", "nameKey": "m.tech.start" }""");

        Assert.Null(Assert.Single(ModLoader.Load(mods.Path).Techs.Techs).ExpectedConnections);
    }

    [Theory]
    [InlineData("""{ "pin": "m.nothing/1", "all": [ { "to": ["+"] } ] }""", "m.nothing")]
    [InlineData("""{ "pin": "m.chip/4", "all": [ { "to": ["+"] } ] }""", "pin 4")]
    [InlineData("""{ "pin": "m.chip/0", "all": [ { "to": ["+"] } ] }""", "m.chip/0")]
    [InlineData("""{ "pin": "m.chip", "all": [ { "to": ["+"] } ] }""", "m.chip")]
    [InlineData("""{ "pin": "m.chip/1", "all": [ { "to": ["m.nothing/1"] } ] }""", "m.nothing")]
    [InlineData("""{ "pin": "m.chip/1", "all": [ { "to": ["m.chip/9"] } ] }""", "pin 9")]
    [InlineData("""{ "pin": "m.chip/1", "all": [ { "to": ["+"], "through": "m.nothing" } ] }""", "m.nothing")]
    [InlineData("""{ "pin": "m.chip/1", "all": [] }""", "at least one link")]
    [InlineData("""{ "pin": "m.chip/1", "all": [ { "to": [] } ] }""", "at least one alternative")]
    [InlineData("""{ "pin": "m.chip/1", "all": [ { "to": ["+"] } ], "colour": "red" }""", "colour")]
    public void A_pin_expected_to_unknown_things_or_declared_with_empty_lists_is_refused_naming_the_file(string pin, string said)
    {
        using var mods = ModWithParts();
        var file = mods.Write("m", "techs/start.json", Tech($$"""{{Rails}}, "pins": [ {{pin}} ]"""));

        var error = Assert.Throws<ModLoadException>(() => ModLoader.Load(mods.Path));

        Assert.Equal(file, error.File);
        Assert.Contains(said, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_pin_declared_twice_is_refused_naming_the_file()
    {
        using var mods = ModWithParts();
        var file = mods.Write("m", "techs/start.json", Tech($$"""
            {{Rails}},
            "pins": [ { "pin": "m.chip/1", "all": [ { "to": ["+"] } ] }, { "pin": "m.chip/1", "all": [ { "to": ["-"] } ] } ]
            """));

        var error = Assert.Throws<ModLoadException>(() => ModLoader.Load(mods.Path));

        Assert.Equal(file, error.File);
        Assert.Contains("m.chip/1", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(""" "rails": { "plus": "m.nothing/1", "minus": "m.power/2" } """, "m.nothing")]
    [InlineData(""" "rails": { "plus": "m.power/1", "minus": "m.power/3" } """, "pin 3")]
    [InlineData(""" "rails": { "plus": "m.power/1" } """, "minus")]
    [InlineData("", "rails")]
    public void Rails_that_are_unknown_or_missing_are_refused_naming_the_file(string rails, string said)
    {
        using var mods = ModWithParts();
        var comma = rails.Length == 0 ? "" : ",";
        var file = mods.Write("m", "techs/start.json", Tech($$"""{{rails}}{{comma}} "pins": [ { "pin": "m.chip/1", "all": [ { "to": ["+"] } ] } ]"""));

        var error = Assert.Throws<ModLoadException>(() => ModLoader.Load(mods.Path));

        Assert.Equal(file, error.File);
        Assert.Contains(said, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Expected_connections_with_no_pin_are_refused_naming_the_file()
    {
        using var mods = ModWithParts();
        var file = mods.Write("m", "techs/start.json", Tech($$"""{{Rails}}, "pins": []"""));

        Assert.Equal(file, Assert.Throws<ModLoadException>(() => ModLoader.Load(mods.Path)).File);
    }
}
