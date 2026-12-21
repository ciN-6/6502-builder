using RetroComputer.Game.Mods;
using RetroComputer.Modding;

namespace RetroComputer.Game.Tests;

/// <summary>The named values the game publishes from the data of every part and tech it loads.</summary>
public sealed class NamedValuePublishingTests
{
    [Fact]
    public void Every_part_publishes_its_name_and_price_and_those_of_its_grades()
    {
        using var mods = new TestMods();
        mods.Mod("shop");
        mods.Part("shop", "cpu.json", "shop.cpu", price: 8);
        mods.Write("shop", "parts/wire.json", """
            {
              "id": "shop.wire", "nameKey": "shop.part.wire",
              "package": { "kind": "wire" },
              "grades": [ { "id": "solid", "nameKey": "shop.grade.solid", "price": 0.25,
                            "quantities": [ { "id": "resistance", "value": 0.05, "unit": "Ω" } ] } ]
            }
            """);

        var values = ModLoader.Load(mods.Path).Values;

        Assert.Equal(NamedValue.Key("shop.cpu.name", "shop.cpu"), Get(values, "shop.cpu.name"));
        Assert.Equal(NamedValue.Money("shop.cpu.price", new Money(800)), Get(values, "shop.cpu.price"));
        Assert.Equal(NamedValue.Key("shop.wire.grade.solid.name", "shop.grade.solid"), Get(values, "shop.wire.grade.solid.name"));
        Assert.Equal(NamedValue.Money("shop.wire.grade.solid.price", new Money(25)), Get(values, "shop.wire.grade.solid.price"));
        Assert.Equal(NamedValue.Quantity("shop.wire.grade.solid.resistance", 0.05, "Ω", 2), Get(values, "shop.wire.grade.solid.resistance"));
    }

    [Fact]
    public void Every_tech_publishes_its_name_the_money_it_pays_its_batch_its_ceiling_and_its_thresholds()
    {
        using var mods = new TestMods();
        mods.Mod("full");
        mods.Part("full", "cpu.json", "full.cpu");
        mods.Write("full", "techs/start.json", """{ "id": "full.start", "nameKey": "full.tech.start", "successConditions": [ { "validation": "full.nop", "metric": "work-units-per-second", "threshold": 0 } ] }""");
        mods.Write("full", "techs/fast.json", """
            {
              "id": "full.fast", "nameKey": "full.tech.fast",
              "unlockConditions": [ { "succeeded": "full.start" } ],
              "successConditions": [ { "validation": "full.nop", "metric": "work-units-per-second", "threshold": 1500 } ],
              "batch": [ { "part": "full.cpu", "count": 3 } ],
              "money": 20,
              "simulationSpeedCeiling": 4
            }
            """);

        var values = ModLoader.Load(mods.Path).Values;

        Assert.Equal(NamedValue.Key("full.fast.name", "full.tech.fast"), Get(values, "full.fast.name"));
        Assert.Equal(NamedValue.Money("full.fast.money", new Money(2000)), Get(values, "full.fast.money"));
        Assert.Equal(NamedValue.Number("full.fast.batch.full.cpu", 3), Get(values, "full.fast.batch.full.cpu"));
        Assert.Equal(NamedValue.Number("full.fast.simulation-speed-ceiling", 4), Get(values, "full.fast.simulation-speed-ceiling"));
        Assert.Equal(
            NamedValue.Number("full.fast.threshold.full.nop.work-units-per-second", 1500),
            Get(values, "full.fast.threshold.full.nop.work-units-per-second"));
    }

    [Fact]
    public void A_value_is_published_from_the_data_that_won_a_conflict()
    {
        using var mods = new TestMods();
        mods.Mod("base");
        mods.Mod("better", dependencies: ["base"]);
        mods.Part("base", "thing.json", "base.thing", price: 1);
        mods.Part("better", "thing.json", "base.thing", price: 2);

        Assert.Equal(NamedValue.Money("base.thing.price", new Money(200)), Get(ModLoader.Load(mods.Path).Values, "base.thing.price"));
    }

    private static NamedValue Get(NamedValues values, string name)
    {
        Assert.True(values.TryGet(name, out var value), $"No value {name}");
        return value;
    }
}
