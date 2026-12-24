using RetroComputer.Game.Mods;
using RetroComputer.Modding;

namespace RetroComputer.Game.Tests;

/// <summary>The mod loader, on small mods of data files written for the test.</summary>
public sealed class ModLoaderTests
{
    [Fact]
    public void Mods_load_after_their_dependencies_then_by_id()
    {
        using var mods = new TestMods();
        mods.Mod("delta");
        mods.Mod("alpha", dependencies: ["charlie"]);
        mods.Mod("charlie", dependencies: ["delta"]);
        mods.Mod("bravo");

        var loaded = ModLoader.Load(mods.Path);

        Assert.Equal(["bravo", "delta", "charlie", "alpha"], loaded.Mods.Select(mod => mod.Id));
        Assert.Empty(loaded.Refused);
        Assert.Equal(Path.Combine(mods.Path, "alpha"), loaded.Mods[^1].Folder);
    }

    [Fact]
    public void On_a_conflict_the_last_mod_loaded_wins_and_the_conflict_is_reported()
    {
        using var mods = new TestMods();
        mods.Mod("base");
        mods.Mod("better", dependencies: ["base"]);
        mods.Part("base", "thing.json", "base.thing", price: 1);
        mods.Part("better", "thing.json", "base.thing", price: 2);
        mods.Write("base", "techs/start.json", """{ "id": "base.start", "nameKey": "base.tech.start", "money": 1 }""");
        mods.Write("better", "techs/start.json", """{ "id": "base.start", "nameKey": "base.tech.start", "money": 3 }""");

        var loaded = ModLoader.Load(mods.Path);

        Assert.True(loaded.Parts.TryGet("base.thing", out var thing));
        Assert.Equal(new Money(200), thing.Data.Price);
        Assert.True(loaded.Techs.TryGet("base.start", out var start));
        Assert.Equal(new Money(300), start.Money);
        Assert.Equal(
            [new ModConflict(ModContent.Part, "base.thing", "base", "better"), new ModConflict(ModContent.Tech, "base.start", "base", "better")],
            loaded.Conflicts);
    }

    [Fact]
    public void A_mod_built_against_another_major_contract_version_is_refused_and_so_are_the_mods_that_depend_on_it()
    {
        using var mods = new TestMods();
        var current = ContractVersion.Current;
        mods.Mod("old", contract: $"{current.Major + 1}.0.0");
        mods.Mod("child", dependencies: ["old"]);
        mods.Mod("fine");
        mods.Part("old", "thing.json", "old.thing");

        var loaded = ModLoader.Load(mods.Path);

        Assert.Equal(["fine"], loaded.Mods.Select(mod => mod.Id));
        Assert.Equal(
            [("child", ModRefusal.RefusedDependency, "old"), ("old", ModRefusal.ContractVersion, null)],
            loaded.Refused.Select(refused => (refused.Mod.Id, refused.Reason, refused.Other)));
        Assert.False(loaded.Parts.TryGet("old.thing", out _));
    }

    [Fact]
    public void A_mod_whose_dependency_is_missing_is_refused()
    {
        using var mods = new TestMods();
        mods.Mod("lonely", dependencies: ["nowhere"]);

        var refused = Assert.Single(ModLoader.Load(mods.Path).Refused);

        Assert.Equal(("lonely", ModRefusal.MissingDependency, "nowhere"), (refused.Mod.Id, refused.Reason, refused.Other));
    }

    [Fact]
    public void An_invalid_tech_graph_is_refused_with_an_error_naming_the_file()
    {
        using var mods = new TestMods();
        mods.Mod("loop");
        mods.Part("loop", "a.json", "loop.a");
        mods.Part("loop", "b.json", "loop.b");
        mods.Write("loop", "techs/a.json", """
            { "id": "loop.a", "nameKey": "loop.tech.a",
              "unlockConditions": [ { "succeeded": "loop.b" } ],
              "successConditions": [ { "validation": "full.nop", "metric": "work-units-per-second", "threshold": 0 } ] }
            """);
        var b = mods.Write("loop", "techs/b.json", """
            { "id": "loop.b", "nameKey": "loop.tech.b",
              "unlockConditions": [ { "succeeded": "loop.a" } ],
              "successConditions": [ { "validation": "full.nop", "metric": "work-units-per-second", "threshold": 0 } ] }
            """);

        var error = Assert.Throws<ModLoadException>(() => ModLoader.Load(mods.Path));

        Assert.Contains("cycle", error.Message, StringComparison.Ordinal);
        Assert.True(error.File == b || error.File == Path.Combine(mods.Path, "loop", "techs", "a.json"), error.File);
    }

    [Fact]
    public void A_tech_file_with_a_part_placed_condition_is_refused_with_an_error_naming_the_file()
    {
        using var mods = new TestMods();
        mods.Mod("old");
        mods.Part("old", "cpu.json", "old.cpu");
        var tech = mods.Write("old", "techs/placing.json", """
            { "id": "old.placing", "nameKey": "old.tech.placing", "unlockConditions": [ { "partPlaced": "old.cpu" } ] }
            """);

        var error = Assert.Throws<ModLoadException>(() => ModLoader.Load(mods.Path));

        Assert.Equal(tech, error.File);
        Assert.StartsWith(tech, error.Message, StringComparison.Ordinal);
        Assert.Contains("partPlaced", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_unlock_condition_without_a_tech_that_succeeded_is_refused_with_an_error_naming_the_file()
    {
        using var mods = new TestMods();
        mods.Mod("old");
        var tech = mods.Write("old", "techs/empty.json", """
            { "id": "old.empty", "nameKey": "old.tech.empty", "unlockConditions": [ { } ] }
            """);

        var error = Assert.Throws<ModLoadException>(() => ModLoader.Load(mods.Path));

        Assert.Equal(tech, error.File);
    }

    [Fact]
    public void A_tech_lists_the_parts_it_unlocks_each_at_a_grade_or_the_lowest()
    {
        using var mods = new TestMods();
        mods.Mod("shop");
        mods.Write("shop", "parts/clock.json", """
            { "id": "shop.clock", "nameKey": "shop.clock", "price": 10, "equipment": true,
              "package": { "kind": "module", "pins": 1 }, "pins": [ { "name": "OUT", "kind": "push-pull" } ],
              "grades": [ { "id": "slow", "nameKey": "shop.slow", "price": 10 }, { "id": "fast", "nameKey": "shop.fast", "price": 30 } ] }
            """);
        mods.Write("shop", "techs/faster.json", """
            { "id": "shop.faster", "nameKey": "shop.tech.faster",
              "unlockedParts": [ { "part": "shop.clock", "grade": "fast", "sale": "completion" }, { "part": "shop.clock", "sale": "unlock" } ] }
            """);

        var tech = Assert.Single(ModLoader.Load(mods.Path).Techs.Techs);

        Assert.Equal([new UnlockedPart("shop.clock", "fast", SaleMoment.Completion), new UnlockedPart("shop.clock", null, SaleMoment.Unlock)], tech.UnlockedParts);
    }

    [Fact]
    public void A_tech_file_with_a_batch_is_refused_with_an_error_naming_the_file()
    {
        using var mods = new TestMods();
        mods.Mod("old");
        mods.Part("old", "cpu.json", "old.cpu");
        var file = mods.Write("old", "techs/start.json", """
            { "id": "old.start", "nameKey": "old.tech.start", "batch": [ { "part": "old.cpu", "count": 1 } ] }
            """);

        var error = Assert.Throws<ModLoadException>(() => ModLoader.Load(mods.Path));

        Assert.Equal(file, error.File);
    }

    [Theory]
    [InlineData("")]
    [InlineData(", \"sale\": \"sometime\"")]
    public void An_unlocked_part_without_a_known_sale_moment_is_refused_with_an_error_naming_the_file(string sale)
    {
        using var mods = new TestMods();
        mods.Mod("old");
        mods.Part("old", "cpu.json", "old.cpu");
        var file = mods.Write("old", "techs/start.json", $$"""
            { "id": "old.start", "nameKey": "old.tech.start", "unlockedParts": [ { "part": "old.cpu"{{sale}} } ] }
            """);

        var error = Assert.Throws<ModLoadException>(() => ModLoader.Load(mods.Path));

        Assert.Equal(file, error.File);
    }

    [Fact]
    public void A_tech_naming_an_unknown_part_is_refused_with_an_error_naming_the_file()
    {
        using var mods = new TestMods();
        mods.Mod("typo");
        var file = mods.Write("typo", "techs/start.json", """
            { "id": "typo.start", "nameKey": "typo.tech.start", "unlockedParts": [ { "part": "typo.nothing", "sale": "unlock" } ] }
            """);

        var error = Assert.Throws<ModLoadException>(() => ModLoader.Load(mods.Path));

        Assert.Equal(file, error.File);
        Assert.Contains("typo.nothing", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("parts/broken.json", """{ "id": "broken.part", """)]
    [InlineData("parts/broken.json", """{ "id": "broken.part", "nameKey": "k", "package": { "kind": "module", "pins": 1 }, "pins": [], "price": 1 }""")]
    [InlineData("parts/broken.json", """{ "id": "broken.part", "nameKey": "k", "package": { "kind": "can" } }""")]
    [InlineData("parts/broken.json", """{ "id": "broken.part", "nameKey": "k", "package": { "kind": "board" }, "price": 0.001 }""")]
    [InlineData("parts/broken.json", """{ "id": "broken.part", "nameKey": "k", "package": { "kind": "headers", "widthMils": 100, "headers": [] } }""")]
    [InlineData("parts/broken.json", """{ "id": "broken.part", "nameKey": "k", "package": { "kind": "headers", "widthMils": 100, "heightMils": 100, "headers": [ { "xMils": 0, "yMils": 0, "direction": "up", "pins": [1] } ] }, "pins": [ { "name": "A", "kind": "input" } ] }""")]
    [InlineData("parts/broken.json", """{ "id": "broken.part", "nameKey": "k", "package": { "kind": "board" }, "colour": "red" }""")]
    [InlineData("parts/broken.json", """{ "id": "broken.part", "nameKey": "k", "package": { "kind": "board" }, "class": "Broken.Part" }""")]
    [InlineData("parts/broken.json", """{ "id": "broken.part", "nameKey": "k", "package": { "kind": "module", "pins": 1 }, "pins": [ { "name": "A", "kind": "push-pull", "outputOhms": -1 } ] }""")]
    [InlineData("parts/broken.json", """{ "id": "broken.part", "nameKey": "k", "package": { "kind": "module", "pins": 1 }, "pins": [ { "name": "A", "kind": "analog" } ], "analogElements": [ { "kind": "coil", "pins": [1], "volts": 2 } ] }""")]
    [InlineData("parts/broken.json", """{ "id": "broken.part", "nameKey": "k", "package": { "kind": "module", "pins": 1 }, "pins": [ { "name": "A", "kind": "analog" } ], "analogElements": [ { "kind": "source", "pins": [1], "volts": 2 } ] }""")]
    [InlineData("parts/broken.json", """{ "id": "broken.part", "nameKey": "k", "package": { "kind": "module", "pins": 1 }, "pins": [ { "name": "A", "kind": "analog" } ], "analogElements": [ { "kind": "source", "pins": [2], "siemens": 0.001, "volts": 2 } ] }""")]
    [InlineData("parts/broken.json", """{ "id": "broken.part", "nameKey": "k", "package": { "kind": "module", "pins": 1 }, "pins": [ { "name": "A", "kind": "analog" } ], "analogElements": [ { "kind": "one-way", "pins": [1], "volts": 2, "ohms": 10 } ] }""")]
    [InlineData("parts/broken.json", """{ "id": "broken.part", "nameKey": "k", "package": { "kind": "module", "pins": 2 }, "pins": [ { "name": "A", "kind": "passive" }, { "name": "K", "kind": "passive" } ], "analogElements": [ { "kind": "one-way", "pins": [1, 2], "volts": 2, "ohms": 10, "maxAmperes": 0 } ] }""")]
    [InlineData("parts/broken.json", """{ "id": "broken.part", "nameKey": "k", "package": { "kind": "module", "pins": 2 }, "pins": [ { "name": "A", "kind": "passive" }, { "name": "K", "kind": "passive" } ], "resistors": [ { "pins": [1, 2], "ohms": 10, "maxWatts": -1 } ] }""")]
    [InlineData("parts/broken.json", """{ "id": "broken.part", "nameKey": "k", "package": { "kind": "module", "pins": 2 }, "pins": [ { "name": "A", "kind": "passive" }, { "name": "B", "kind": "passive" } ], "analogElements": [ { "kind": "variable-resistor", "pins": [1, 2], "control": "angle", "ohmsAtFirstStop": 0 } ] }""")]
    [InlineData("parts/broken.json", """{ "id": "broken.part", "nameKey": "k", "package": { "kind": "module", "pins": 2 }, "pins": [ { "name": "A", "kind": "passive" }, { "name": "B", "kind": "passive" } ], "analogElements": [ { "kind": "variable-resistor", "pins": [1, 2], "control": "angle", "ohmsAtFirstStop": 0, "ohmsAtLastStop": 100 } ] }""")]
    [InlineData("parts/broken.json", """{ "id": "broken.part", "nameKey": "k", "package": { "kind": "module", "pins": 2 }, "pins": [ { "name": "A", "kind": "passive" }, { "name": "B", "kind": "passive" } ], "controls": [ { "id": "angle", "nameKey": "k", "kind": "knob", "knobPositions": 1 } ] }""")]
    [InlineData("parts/broken.json", """{ "id": "broken.part", "nameKey": "k", "package": { "kind": "module", "pins": 2 }, "pins": [ { "name": "A", "kind": "passive" }, { "name": "B", "kind": "passive" } ], "controls": [ { "id": "angle", "nameKey": "k", "kind": "knob", "knobPositions": 10, "initial": 10 } ] }""")]
    [InlineData("parts/broken.json", """{ "id": "broken.part", "nameKey": "k", "package": { "kind": "pattern", "offsets": [ { "xMils": 0, "yMils": 0 } ] }, "pins": [ { "name": "A", "kind": "passive" } ] }""")]
    [InlineData("parts/broken.json", """{ "id": "broken.part", "nameKey": "k", "package": { "kind": "pattern", "body": { "x": 0, "y": 0, "width": 1, "height": 1 }, "offsets": [ { "xMils": 50, "yMils": 0 } ] }, "pins": [ { "name": "A", "kind": "passive" } ] }""")]
    [InlineData("techs/broken.json", """{ "id": "broken.tech", "nameKey": "k", "unlockConditions": [ {} ] }""")]
    [InlineData("mod.json", """{ "id": "broken", "version": "one", "contract": "0.0.0" }""")]
    public void An_invalid_file_is_an_error_naming_it(string file, string content)
    {
        using var mods = new TestMods();
        mods.Mod("broken");
        var path = mods.Write("broken", file, content);

        var error = Assert.Throws<ModLoadException>(() => ModLoader.Load(mods.Path));

        Assert.Equal(path, error.File);
    }

    [Fact]
    public void A_part_file_says_everything_its_data_holds()
    {
        using var mods = new TestMods();
        mods.Mod("full");
        mods.Write("full", "parts/scope.json", """
            {
              // Comments and trailing commas are allowed.
              "id": "full.scope",
              "nameKey": "full.part.scope",
              "package": { "kind": "dip", "pins": 2, "width": "narrow" },
              "pins": [ { "name": "IN", "kind": "schmitt-input" }, { "name": "GND", "kind": "ground" }, ],
              "equipment": true,
              "grades": [ { "id": "cheap", "nameKey": "full.grade.cheap", "price": 0.5,
                            "quantities": [ { "id": "bandwidth", "value": 20000000, "unit": "Hz" } ],
                            "selectorLimits": [ { "control": "range", "positions": 1 } ] },
                          { "id": "good", "nameKey": "full.grade.good", "price": 12.25 } ],
              "controls": [ { "id": "range", "nameKey": "full.control.range", "kind": "selector", "positions": [ "full.range.low", "full.range.high" ],
                              "bounds": { "x": 10, "y": -200, "width": 150, "height": 100 } },
                            { "id": "run", "nameKey": "full.control.run", "kind": "push-button" } ],
              "visualChannels": [ "trace" ],
              "reading": [ { "id": "samples", "kind": "bytes", "length": 64 } ],
              "holes": [ { "name": "h1", "xMils": 0, "yMils": 100 }, { "name": "h2", "xMils": 100, "yMils": 100 } ],
              "holeGroups": [ [ "h1", "h2" ] ],
            }
            """);

        var part = Assert.Single(ModLoader.Load(mods.Path).Parts.Parts);
        var data = part.Data;

        Assert.Equal(("full.scope", "full.part.scope", default(Money)), (data.Id, data.NameKey, data.Price));
        Assert.Equal(new DipPackage(2, DipWidth.Narrow), data.Package);
        Assert.Equal([new PinData(1, "IN", PinKind.SchmittInput), new PinData(2, "GND", PinKind.Ground)], data.Pins);
        Assert.Equal(["cheap", "good"], data.Grades.Select(grade => grade.Id));
        Assert.Equal((new Money(50), new Money(1225)), (data.Grades[0].Price, data.Grades[1].Price));
        Assert.Equal(new GradeQuantity("bandwidth", 20_000_000, "Hz"), Assert.Single(data.Grades[0].Quantities));
        Assert.Equal(new SelectorLimit("range", 1), Assert.Single(data.Grades[0].SelectorLimits));
        Assert.Empty(data.Grades[1].SelectorLimits);
        Assert.True(data.IsEquipment);
        Assert.Equal(["range", "run"], data.Controls.Select(control => control.Id));
        Assert.Equal(new PaintRectangle(10, -200, 150, 100), data.Controls[0].Bounds);
        Assert.Null(data.Controls[1].Bounds);
        Assert.Equal(["full.range.low", "full.range.high"], data.Controls[0].PositionKeys);
        Assert.Equal(ControlKind.PushButton, data.Controls[1].Kind);
        Assert.Equal([new VisualChannelData("trace")], data.VisualChannels);
        Assert.Equal(64, data.Reading!.Size);
        Assert.Equal(ReadingFieldKind.Bytes, data.Reading.Fields[0].Kind);
        Assert.Equal([new HoleData("h1", 0, 100), new HoleData("h2", 100, 100)], data.Holes);
        Assert.Equal(["h1", "h2"], Assert.Single(data.HoleGroups).Holes);
        Assert.Null(part.CreateChip());
    }

    [Fact]
    public void A_part_file_gives_a_grade_its_own_holes_and_levels_to_its_hole_groups()
    {
        using var mods = new TestMods();
        mods.Mod("full");
        mods.Write("full", "parts/board.json", """
            {
              "id": "full.board", "nameKey": "full.part.board", "package": { "kind": "board" },
              "grades": [ { "id": "standard", "nameKey": "full.grade.standard", "price": 1 },
                          { "id": "powered", "nameKey": "full.grade.powered", "price": 2,
                            "holes": [ { "name": "h1", "xMils": 0, "yMils": 0 }, { "name": "h2", "xMils": 100, "yMils": 0 }, { "name": "h3", "xMils": 200, "yMils": 0 } ],
                            "holeGroups": [ [ "h1", "h2" ], { "holes": [ "h3" ], "level": "five-volts" } ] } ],
              "holes": [ { "name": "h1", "xMils": 0, "yMils": 0 }, { "name": "h2", "xMils": 100, "yMils": 0 } ],
              "holeGroups": [ { "holes": [ "h1" ], "level": "ground" }, [ "h2" ] ]
            }
            """);

        var data = Assert.Single(ModLoader.Load(mods.Path).Parts.Parts).Data;

        Assert.Equal(2, data.HolesAt("standard").Count);
        Assert.Equal(HoleLevel.Ground, data.HoleGroupsAt("standard")[0].Level);
        Assert.Null(data.HoleGroupsAt("standard")[1].Level);
        Assert.Equal(3, data.HolesAt("powered").Count);
        Assert.Null(data.HoleGroupsAt("powered")[0].Level);
        Assert.Equal(HoleLevel.FiveVolts, data.HoleGroupsAt("powered")[1].Level);
    }

    [Fact]
    public void A_part_file_declares_a_supply_for_the_part_and_for_a_grade()
    {
        using var mods = new TestMods();
        mods.Mod("full");
        mods.Write("full", "parts/board.json", """
            {
              "id": "full.board", "nameKey": "full.part.board", "package": { "kind": "board" },
              "grades": [ { "id": "standard", "nameKey": "full.grade.standard", "price": 1 },
                          { "id": "powered", "nameKey": "full.grade.powered", "price": 2,
                            "supply": { "nameKey": "full.supply.powered", "maxAmperes": 1.0, "shortCircuitAmperes": 3.0 } } ]
            }
            """);
        mods.Write("full", "parts/module.json", """
            {
              "id": "full.module", "nameKey": "full.part.module", "package": { "kind": "module", "pins": 2 },
              "pins": [ { "name": "+5V", "kind": "push-pull" }, { "name": "GND", "kind": "push-pull" } ],
              "supply": { "nameKey": "full.supply.module", "maxAmperes": 0.5, "shortCircuitAmperes": 2.0 }
            }
            """);

        var parts = ModLoader.Load(mods.Path).Parts.Parts.ToDictionary(part => part.Data.Id, part => part.Data);

        Assert.Null(parts["full.board"].SupplyAt("standard"));
        Assert.Equal(new SupplyData("full.supply.powered", 1, 3), parts["full.board"].SupplyAt("powered"));
        Assert.Equal(new SupplyData("full.supply.module", 0.5, 2), parts["full.module"].Supply);
    }

    [Fact]
    public void A_part_file_with_a_supply_that_carries_no_current_is_refused()
    {
        using var mods = new TestMods();
        mods.Mod("full");
        mods.Write("full", "parts/module.json", """
            {
              "id": "full.module", "nameKey": "full.part.module", "package": { "kind": "module", "pins": 1 },
              "pins": [ { "name": "+5V", "kind": "push-pull" } ],
              "supply": { "nameKey": "full.supply.module", "maxAmperes": 0, "shortCircuitAmperes": 2.0 }
            }
            """);

        Assert.Throws<ModLoadException>(() => ModLoader.Load(mods.Path));
    }

    [Fact]
    public void A_part_file_with_an_unknown_hole_level_is_refused()
    {
        using var mods = new TestMods();
        mods.Mod("full");
        mods.Write("full", "parts/board.json", """
            {
              "id": "full.board", "nameKey": "full.part.board", "package": { "kind": "board" },
              "holes": [ { "name": "h1", "xMils": 0, "yMils": 0 } ],
              "holeGroups": [ { "holes": [ "h1" ], "level": "twelve-volts" } ]
            }
            """);

        Assert.Throws<ModLoadException>(() => ModLoader.Load(mods.Path));
    }

    [Fact]
    public void A_part_file_declares_its_analog_elements_and_the_internal_resistance_of_an_output()
    {
        using var mods = new TestMods();
        mods.Mod("full");
        mods.Write("full", "parts/lamp.json", """
            {
              "id": "full.lamp", "nameKey": "full.part.lamp", "package": { "kind": "module", "pins": 2 },
              "pins": [ { "name": "OUT", "kind": "push-pull", "outputOhms": 50 }, { "name": "V0", "kind": "analog" } ],
              "analogElements": [ { "kind": "source", "pins": [2], "siemens": 0.0001, "volts": 5 },
                                  { "kind": "one-way", "pins": [1, 2], "volts": 2, "ohms": 10, "nameKey": "full.lamp.light", "maxAmperes": 0.03 } ],
              "resistors": [ { "pins": [1, 2], "ohms": 100, "maxWatts": 0.25 } ]
            }
            """);

        var data = Assert.Single(ModLoader.Load(mods.Path).Parts.Parts).Data;

        Assert.Equal((50, 0), (data.Pins[0].OutputOhms, data.Pins[1].OutputOhms));
        var source = Assert.IsType<SourceElementData>(data.AnalogElements[0]);
        Assert.Equal((2, 0.0001, 5), (source.Pin, source.Siemens, source.Volts));
        var oneWay = Assert.IsType<OneWayElementData>(data.AnalogElements[1]);
        Assert.Equal((1, 2, 2, 10), (oneWay.Anode, oneWay.Cathode, oneWay.ThresholdVolts, oneWay.Ohms));
        Assert.Equal(("full.lamp.light", 0.03), (oneWay.NameKey, oneWay.MaxAmperes));
        Assert.Equal((null, null), (source.NameKey, source.MaxAmperes));
        Assert.Equal(0.25, Assert.Single(data.Resistors).MaxWatts);
    }

    [Fact]
    public void A_part_file_declares_the_legs_of_a_DIP_and_the_edges_of_an_output()
    {
        using var mods = new TestMods();
        mods.Mod("full");
        mods.Write("full", "parts/can.json", """
            {
              "id": "full.can", "nameKey": "full.part.can", "package": { "kind": "dip", "pins": 4, "width": "narrow", "legs": [1, 4] },
              "pins": [ { "name": "OUT", "kind": "push-pull", "edgeNanoseconds": 3 }, { "name": "NC", "kind": "not-connected" },
                        { "name": "NC", "kind": "not-connected" }, { "name": "VCC", "kind": "power" } ]
            }
            """);

        var data = Assert.Single(ModLoader.Load(mods.Path).Parts.Parts).Data;

        Assert.Equal(new DipPackage(4, DipWidth.Narrow) { Legs = [1, 4] }, data.Package);
        Assert.Equal((3, 0), (data.Pins[0].EdgeNanoseconds, data.Pins[3].EdgeNanoseconds));
    }

    [Fact]
    public void A_part_file_declares_the_thresholds_of_an_edge_pin_and_a_decoupling_capacitor()
    {
        using var mods = new TestMods();
        mods.Mod("full");
        mods.Write("full", "parts/cap.json", """
            {
              "id": "full.cap", "nameKey": "full.part.cap", "package": { "kind": "two-lead", "maxSpan": 3 },
              "pins": [ { "name": "1", "kind": "passive" }, { "name": "2", "kind": "passive", "edge": { "lowVolts": 1, "highVolts": 4 } } ],
              "decoupling": { "pins": [1, 2], "reachMils": 1500 }
            }
            """);

        var data = Assert.Single(ModLoader.Load(mods.Path).Parts.Parts).Data;

        Assert.Equal(new DecouplingData(1, 2, 1500), data.Decoupling);
        Assert.Equal((null, new EdgeThresholds(1, 4)), (data.Pins[0].Edge, data.Pins[1].Edge));
    }

    [Fact]
    public void A_part_file_declares_a_knob_a_variable_resistor_and_a_pin_pattern()
    {
        using var mods = new TestMods();
        mods.Mod("full");
        mods.Write("full", "parts/trimmer.json", """
            {
              "id": "full.trimmer", "nameKey": "full.part.trimmer",
              "package": { "kind": "pattern", "offsets": [ { "xMils": 0, "yMils": 0 }, { "xMils": 100, "yMils": -100 }, { "xMils": 200, "yMils": 0 } ],
                           "body": { "x": -87.5, "y": -300, "width": 375, "height": 375 } },
              "pins": [ { "name": "1", "kind": "passive" }, { "name": "2", "kind": "passive" }, { "name": "3", "kind": "passive" } ],
              "controls": [ { "id": "angle", "nameKey": "full.angle", "kind": "knob", "knobPositions": 281, "initial": 140 } ],
              "analogElements": [ { "kind": "variable-resistor", "pins": [1, 2], "control": "angle", "ohmsAtFirstStop": 0, "ohmsAtLastStop": 10000 } ]
            }
            """);

        var data = Assert.Single(ModLoader.Load(mods.Path).Parts.Parts).Data;

        Assert.Equal(
            new PinPatternPackage([new PaintPoint(0, 0), new PaintPoint(100, -100), new PaintPoint(200, 0)], new PaintRectangle(-87.5, -300, 375, 375)),
            data.Package);
        var knob = Assert.Single(data.Controls);
        Assert.Equal((ControlKind.Knob, 281, 140), (knob.Kind, knob.ValueCount, knob.InitialValue));
        var resistor = Assert.IsType<VariableResistorData>(Assert.Single(data.AnalogElements));
        Assert.Equal((1, 2, 0, 10_000, "angle"), (resistor.FirstPin, resistor.SecondPin, resistor.OhmsAtFirstStop, resistor.OhmsAtLastStop, resistor.ControlId));
    }

    [Fact]
    public void An_instrument_s_board_lists_its_headers_in_its_part_file()
    {
        using var mods = new TestMods();
        mods.Mod("full");
        mods.Write("full", "parts/logger.json", """
            {
              "id": "full.logger",
              "nameKey": "full.part.logger",
              "package": { "kind": "headers", "widthMils": 1000, "heightMils": 600,
                           "headers": [ { "xMils": 100, "yMils": 100, "direction": "across", "pins": [ 2, 1 ] },
                                        { "xMils": 900, "yMils": 200, "direction": "down", "pins": [ 3 ] } ] },
              "pins": [ { "name": "A", "kind": "input" }, { "name": "B", "kind": "input" }, { "name": "GND", "kind": "not-connected" } ]
            }
            """);

        var data = Assert.Single(ModLoader.Load(mods.Path).Parts.Parts).Data;

        Assert.Equal(
            new HeaderPackage(1000, 600, [new PinHeader(100, 100, HeaderDirection.Across, [2, 1]), new PinHeader(900, 200, HeaderDirection.Down, [3])]),
            data.Package);
    }

    [Fact]
    public void A_tech_file_says_everything_a_tech_holds()
    {
        using var mods = new TestMods();
        mods.Mod("full");
        mods.Part("full", "cpu.json", "full.cpu");
        mods.Part("full", "clock.json", "full.clock");
        mods.Write("full", "techs/start.json", """
            { "id": "full.start", "nameKey": "full.tech.start", "unlockedParts": [ { "part": "full.cpu", "sale": "unlock" } ],
              "successConditions": [ { "validation": "full.nop", "metric": "work-units-per-second", "threshold": 0.5 } ] }
            """);
        mods.Write("full", "techs/clock.json", """
            {
              "id": "full.clock",
              "nameKey": "full.tech.clock",
              "unlockConditions": [
                { "succeeded": "full.start" }
              ],
              "unlockedParts": [ { "part": "full.clock", "sale": "unlock" } ],
              "money": 20,
              "panels": [ "editor" ],
              "simulationSpeedCeiling": 2,
              "successConditions": [ { "validation": "full.blink", "metric": "work-units-per-second", "threshold": 3 }, { "validation": "full.nop", "metric": "latency", "threshold": 0 } ],
              "hints": [ "full.hint.clock.1", "full.hint.clock.2" ],
              "partsToPlace": [ { "part": "full.cpu", "count": 1 }, { "part": "full.clock", "count": 2 } ]
            }
            """);

        var techs = ModLoader.Load(mods.Path).Techs;

        // In tree order: the clock needs the start, which puts the CPU on sale.
        Assert.Equal(["full.start", "full.clock"], techs.Techs.Select(tech => tech.Id));
        var clock = techs.Techs[1];
        Assert.Equal("full.tech.clock", clock.NameKey);
        Assert.Equal([new SucceededTech("full.start")], clock.UnlockConditions);
        Assert.Equal([new UnlockedPart("full.clock", null, SaleMoment.Unlock)], clock.UnlockedParts);
        Assert.Equal(new Money(2000), clock.Money);
        Assert.Equal(["editor"], clock.Panels);
        Assert.Equal(2, clock.SimulationSpeedCeiling);
        Assert.Equal(
            [new SuccessCondition("full.blink", "work-units-per-second", 3), new SuccessCondition("full.nop", "latency", 0)], clock.SuccessConditions);
        Assert.Equal(["full.blink", "full.nop"], clock.Validations);
        Assert.Equal([new SuccessCondition("full.nop", "work-units-per-second", 0.5)], techs.Techs[0].SuccessConditions);
        Assert.Equal(["full.hint.clock.1", "full.hint.clock.2"], clock.Hints);
        Assert.Empty(techs.Techs[0].Hints);
        Assert.Equal([new PartToPlace("full.cpu", 1), new PartToPlace("full.clock", 2)], clock.PartsToPlace);
        Assert.Empty(techs.Techs[0].PartsToPlace);
        Assert.EndsWith(Path.Combine("full", "techs", "clock.json"), clock.Source, StringComparison.Ordinal);
        Assert.Equal(["full.start"], techs.PrerequisitesOf("full.clock"));
    }

    [Theory]
    [InlineData("""{ "part": "bad.nothing", "count": 1 }""", "bad.nothing")]
    [InlineData("""{ "part": "bad.cpu", "count": 0 }""", "at least one")]
    [InlineData("""{ "part": "bad.cpu", "count": -2 }""", "at least one")]
    [InlineData("""{ "part": "bad.wire", "count": 4 }""", "bad.wire")]
    public void Parts_to_place_that_name_an_unknown_part_a_wire_or_a_count_below_one_are_refused_naming_the_file(string entry, string said)
    {
        using var mods = new TestMods();
        mods.Mod("bad");
        mods.Part("bad", "cpu.json", "bad.cpu");
        mods.Write("bad", "parts/wire.json", """{ "id": "bad.wire", "nameKey": "bad.part.wire", "package": { "kind": "wire" }, "price": 1 }""");
        mods.Write("bad", "techs/start.json", $$"""{ "id": "bad.start", "nameKey": "bad.tech.start", "partsToPlace": [ {{entry}} ] }""");

        var error = Assert.Throws<ModLoadException>(() => ModLoader.Load(mods.Path));

        Assert.EndsWith(Path.Combine("techs", "start.json"), error.File, StringComparison.Ordinal);
        Assert.Contains(said, error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{ "kind": "wire" }""", 1)]
    [InlineData("""{ "kind": "wire", "conductors": 8 }""", 8)]
    public void A_wire_package_has_one_conductor_unless_it_says_more(string package, int conductors)
    {
        using var mods = new TestMods();
        mods.Mod("cab");
        mods.Write("cab", "parts/cable.json", $$"""{ "id": "cab.cable", "nameKey": "cab.part.cable", "package": {{package}}, "price": 1 }""");

        Assert.True(ModLoader.Load(mods.Path).Parts.TryGet("cab.cable", out var cable));
        var data = cable.Data;

        Assert.Equal(new WirePackage(conductors), data.Package);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-3")]
    [InlineData("2.5")]
    [InlineData("\"eight\"")]
    public void A_wire_package_with_fewer_than_one_conductor_or_a_fraction_is_refused_naming_the_file(string conductors)
    {
        using var mods = new TestMods();
        mods.Mod("cab");
        mods.Write("cab", "parts/cable.json", $$"""{ "id": "cab.cable", "nameKey": "cab.part.cable", "package": { "kind": "wire", "conductors": {{conductors}} }, "price": 1 }""");

        var error = Assert.Throws<ModLoadException>(() => ModLoader.Load(mods.Path));

        Assert.EndsWith(Path.Combine("parts", "cable.json"), error.File, StringComparison.Ordinal);
    }

    [Fact]
    public void A_folder_with_no_mod_file_is_not_a_mod()
    {
        using var mods = new TestMods();
        mods.Mod("real");
        Directory.CreateDirectory(Path.Combine(mods.Path, "notes"));

        Assert.Equal(["real"], ModLoader.Load(mods.Path).Mods.Select(mod => mod.Id));
    }
}
