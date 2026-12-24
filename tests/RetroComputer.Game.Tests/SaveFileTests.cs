using System.Text.Json.Nodes;
using RetroComputer.Game.Drawers;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Game.Tests;

/// <summary>The files of the data folder: a career saved powered off and loaded back, versions, migrations, atomic writes, settings.</summary>
public sealed class SaveFileTests : IDisposable
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);

    private readonly TemporaryFolder _folder = new();
    private readonly DataFolder _data;

    public SaveFileTests()
    {
        _data = new DataFolder(_folder.Path);
    }

    public void Dispose() => _folder.Dispose();

    /// <summary>A career with a little of everything: a build with planted pins, a bent wire and a control set, techs, a condition met, a layout.</summary>
    private static Career SomeCareer()
    {
        var career = TestParts.Career();
        var build = career.MainWorkbench.Build;
        build.Add(new PlacedPart(1, TestParts.Board.Id, null, new WorkbenchPoint(100, 200), []));
        build.Add(new PlacedPart(2, TestParts.High.Id, null, default, [new(1, 1, "a1"), new(2, 1, "c1")]));
        build.Add(new PlacedPart(3, TestParts.Knob.Id, "good", new WorkbenchPoint(-500, 0), []));
        build.Add(new PlacedWire(4, TestParts.Wire.Id, null, CircuitPoint.AtHole(1, "b1"), CircuitPoint.AtPin(3, 1), [new(50, 60)]));
        build.SetControl(3, "mode", 2);
        career.MainWorkbench.LastSeed = 0xDEAD_BEEF_0000_0001;
        career.Inventory.Add(TestParts.Knob.Id, "good", 2);
        career.UnlockReadyTechs(TestTechs.Tree(TestTechs.Start));
        career.DrawerLayout = new DrawerLayout([
            DrawerState.Single(DrawerSide.Left, ["core.tech", "core.inventory"], "core.tech", false, 333),
            DrawerState.Single(DrawerSide.Bottom, ["core.console"], null, true, 180),
        ]);
        return career;
    }

    private static string Describe(Career career)
    {
        var workbench = career.MainWorkbench;
        var parts = workbench.Build.Parts.Select(part =>
            $"{part.Id} {part.PartId} {part.Grade} {part.Position} [{string.Join(", ", part.PlantedPins)}]");
        var wires = workbench.Build.Wires.Select(wire =>
            $"{wire.Id} {wire.PartId} {wire.Grade} {wire.From} {wire.To} [{string.Join(", ", wire.Bends)}]");
        var controls = workbench.Build.Controls.OrderBy(control => control.Key.PartId).Select(control => $"{control.Key} = {control.Value}");
        var layout = career.DrawerLayout?.Drawers.Select(drawer =>
            $"{drawer.Side} {string.Join(",", drawer.Groups[0].Panels)} {drawer.Groups[0].ActivePanel} {drawer.IsOpen} {drawer.Size}");
        return string.Join("\n", [
            $"money {career.Money}", $"seed {workbench.LastSeed}",
            .. career.Inventory.Copies.Select(copies => $"inventory {copies.Key} {copies.Value}"),
            .. career.UnlockedTechs.Select(tech => $"unlocked {tech}"),
            .. parts, .. wires, .. controls, .. layout ?? []]);
    }

    [Fact]
    public void A_career_saved_and_loaded_comes_back_as_it_was_placed()
    {
        var career = SomeCareer();

        _data.SaveCareer("career-1", career, TestParts.Registry(), Noon);
        var loaded = _data.LoadCareer("career-1", TestParts.Registry());

        Assert.Equal(Describe(career), Describe(loaded));
        Assert.Contains("unlocked test.start", Describe(loaded));
        Assert.Contains("inventory PartAtGrade { PartId = test.knob, Grade = good } 3", Describe(loaded));
        Assert.Contains("(3, mode) = 2", Describe(loaded));
    }

    [Fact]
    public void The_career_file_holds_the_rules_state_and_the_workbench_file_the_build()
    {
        _data.SaveCareer("career-1", SomeCareer(), TestParts.Registry(), Noon);

        var career = JsonNode.Parse(File.ReadAllText(_data.CareerFile("career-1")))!.AsObject();
        Assert.Equal("schemaVersion", career.First().Key);
        Assert.Equal(2, (int)career["schemaVersion"]!);
        Assert.Equal("career", (string)career["mode"]!);
        Assert.Equal(12_000, (long)career["money"]!);
        Assert.Equal("Left", (string)career["drawers"]![0]!["side"]!);
        Assert.Equal(["main"], career["workbenches"]!.AsArray().Select(id => (string)id!));
        var knobs = career["inventory"]!.AsArray().Single(copies => (string)copies!["part"]! == "test.knob")!;
        Assert.Equal(("good", 3), ((string)knobs["grade"]!, (int)knobs["count"]!));
        Assert.Null(career["equipmentGrades"]);
        Assert.False(career.ContainsKey("partsPlaced"));

        var workbench = JsonNode.Parse(File.ReadAllText(_data.WorkbenchFile("career-1", "main")))!.AsObject();
        Assert.Equal(1, (int)workbench["schemaVersion"]!);
        var cpu = workbench["parts"]![1]!;
        Assert.Equal("test.high", (string)cpu["part"]!);
        Assert.Equal(ShapeFingerprint.Of(TestParts.High), (string)cpu["shape"]!);
        Assert.Equal(16, ((string)cpu["shape"]!).Length);
        Assert.Equal(0xDEAD_BEEF_0000_0001, (ulong)workbench["lastSeed"]!);
    }

    [Fact]
    public void A_build_is_saved_powered_off_with_nothing_that_only_lives_while_it_runs()
    {
        _data.SaveCareer("career-1", SomeCareer(), TestParts.Registry(), Noon);

        var workbench = JsonNode.Parse(File.ReadAllText(_data.WorkbenchFile("career-1", "main")))!.AsObject();
        Assert.Equal(["schemaVersion", "lastSeed", "parts", "wires", "controls"], workbench.Select(member => member.Key));
    }

    [Fact]
    public void The_drawer_layout_makes_the_round_trip_unknown_panel_ids_included_for_the_view_to_drop()
    {
        var career = new Career
        {
            DrawerLayout = new DrawerLayout([DrawerState.Single(DrawerSide.Top, ["some-mod.retired", "core.console"], "some-mod.retired", true, 250)]),
        };

        _data.SaveCareer("career-1", career, TestParts.Registry(), Noon);
        var loaded = _data.LoadCareer("career-1", TestParts.Registry()).DrawerLayout;

        var top = Assert.Single(loaded!.Drawers);
        Assert.Equal((DrawerSide.Top, "some-mod.retired", true, 250.0), (top.Side, top.Groups[0].ActivePanel, top.IsOpen, top.Size));
        Assert.Equal(["some-mod.retired", "core.console"], top.Groups[0].Panels);
    }

    [Fact]
    public void The_closed_panels_make_the_round_trip_with_the_layout_and_are_omitted_when_there_are_none()
    {
        var layout = new DrawerLayout([DrawerState.Single(DrawerSide.Left, ["core.shop"], null, true, 300)]) { ClosedPanels = ["core.shop", "core.console"] };
        _data.SaveCareer("career-1", new Career { DrawerLayout = layout }, TestParts.Registry(), Noon);

        var loaded = _data.LoadCareer("career-1", TestParts.Registry()).DrawerLayout!;
        Assert.Equal(["core.shop", "core.console"], loaded.ClosedPanels);

        _data.SaveCareer("career-2", new Career { DrawerLayout = layout with { ClosedPanels = [] } }, TestParts.Registry(), Noon);
        Assert.DoesNotContain("closedPanels", File.ReadAllText(_data.CareerFile("career-2")));
        Assert.Empty(_data.LoadCareer("career-2", TestParts.Registry()).DrawerLayout!.ClosedPanels);
    }

    [Fact]
    public void A_drawer_with_several_tab_groups_makes_the_round_trip_with_their_order_and_shares()
    {
        var groups = new[]
        {
            new TabGroupState(["core.console", "core.editor"], "core.editor", 0.7),
            new TabGroupState(["core.tech"], null, 0.3),
        };
        var career = new Career { DrawerLayout = new DrawerLayout([new DrawerState(DrawerSide.Bottom, groups, false, 210)]) };

        _data.SaveCareer("career-1", career, TestParts.Registry(), Noon);
        var bottom = Assert.Single(_data.LoadCareer("career-1", TestParts.Registry()).DrawerLayout!.Drawers);

        Assert.Equal((DrawerSide.Bottom, false, 210.0), (bottom.Side, bottom.IsOpen, bottom.Size));
        Assert.Equal(groups.Select(group => (group.Panels, group.ActivePanel, group.Share)), bottom.Groups.Select(group => (group.Panels, group.ActivePanel, group.Share)));
    }

    [Fact]
    public void A_career_without_a_layout_comes_back_with_the_default_one()
    {
        _data.SaveCareer("career-1", new Career(), TestParts.Registry(), Noon);

        Assert.Null(_data.LoadCareer("career-1", TestParts.Registry()).DrawerLayout);
        Assert.DoesNotContain("drawers", File.ReadAllText(_data.CareerFile("career-1")));
    }

    [Fact]
    public void The_Instruction_panel_s_tech_and_the_techs_marked_as_new_make_the_round_trip()
    {
        var career = new Career { InstructionPanel = new InstructionPanelState("some-mod.retired", ["test.high-and-low", "test.start"]) };

        _data.SaveCareer("career-1", career, TestParts.Registry(), Noon);
        var loaded = _data.LoadCareer("career-1", TestParts.Registry()).InstructionPanel;

        Assert.Equal("some-mod.retired", loaded?.ShownTech);
        Assert.Equal(["test.high-and-low", "test.start"], loaded!.NewTechs);
    }

    [Fact]
    public void The_open_sections_of_each_tech_make_the_round_trip_and_a_file_without_them_still_loads()
    {
        var open = new Dictionary<string, IReadOnlyList<int>> { ["test.start"] = [0, 2], ["test.high-and-low"] = [] };
        var career = new Career { InstructionPanel = new InstructionPanelState("test.start", [], open) };

        _data.SaveCareer("career-1", career, TestParts.Registry(), Noon);
        var loaded = _data.LoadCareer("career-1", TestParts.Registry()).InstructionPanel!;

        Assert.Equal([0, 2], loaded.OpenSections!["test.start"]);
        Assert.Empty(loaded.OpenSections["test.high-and-low"]);

        _data.SaveCareer("career-2", new Career { InstructionPanel = new InstructionPanelState("test.start", []) }, TestParts.Registry(), Noon);
        Assert.Empty(_data.LoadCareer("career-2", TestParts.Registry()).InstructionPanel!.OpenSections ?? new Dictionary<string, IReadOnlyList<int>>());
    }

    [Fact]
    public void The_Datasheets_open_and_their_place_make_the_round_trip_in_the_drawer_layout_even_when_no_mod_gives_a_part_any_more()
    {
        var layout = new DrawerLayout([
            DrawerState.Single(DrawerSide.Right, ["core.datasheet:core.w65c02s", "core.datasheet:some-mod.retired"], "core.datasheet:some-mod.retired", true, 400)]);

        _data.SaveCareer("career-1", new Career { DrawerLayout = layout }, TestParts.Registry(), Noon);

        var loaded = _data.LoadCareer("career-1", TestParts.Registry()).DrawerLayout!;
        Assert.Equal(["core.datasheet:core.w65c02s", "core.datasheet:some-mod.retired"], loaded.Drawers.Single(drawer => drawer.Side == DrawerSide.Right).Groups[0].Panels);
    }

    [Fact]
    public void The_Opcode_sheet_s_processor_and_reading_make_the_round_trip_in_career_json_even_when_no_mod_gives_the_processor_any_more()
    {
        var career = new Career { OpcodeSheetPanel = new OpcodeSheetPanelState("some-mod.retired", OpcodeSheetMode.Grid) };

        _data.SaveCareer("career-1", career, TestParts.Registry(), Noon);

        Assert.Contains("opcodeSheetPanel", File.ReadAllText(_data.CareerFile("career-1")));
        var loaded = _data.LoadCareer("career-1", TestParts.Registry()).OpcodeSheetPanel;
        Assert.Equal("some-mod.retired", loaded?.Processor);
        Assert.Equal(OpcodeSheetMode.Grid, loaded?.Mode);
    }

    [Fact]
    public void A_career_whose_Opcode_sheet_was_never_sent_keeps_nothing_of_it()
    {
        _data.SaveCareer("career-1", new Career(), TestParts.Registry(), Noon);

        Assert.Null(_data.LoadCareer("career-1", TestParts.Registry()).OpcodeSheetPanel);
        Assert.DoesNotContain("opcodeSheetPanel", File.ReadAllText(_data.CareerFile("career-1")));
    }

    [Fact]
    public void A_career_whose_Instruction_panel_was_never_sent_keeps_nothing_of_it()
    {
        _data.SaveCareer("career-1", new Career(), TestParts.Registry(), Noon);

        Assert.Null(_data.LoadCareer("career-1", TestParts.Registry()).InstructionPanel);
        Assert.DoesNotContain("instructionPanel", File.ReadAllText(_data.CareerFile("career-1")));
    }

    // ---- Versions and migrations. ----

    [Fact]
    public void A_file_of_a_newer_schema_version_is_refused_and_left_untouched()
    {
        _data.SaveCareer("career-1", SomeCareer(), TestParts.Registry(), Noon);
        var path = _data.CareerFile("career-1");
        var newer = File.ReadAllText(path).Replace("\"schemaVersion\": 2", "\"schemaVersion\": 3", StringComparison.Ordinal);
        File.WriteAllText(path, newer);

        var refused = Assert.Throws<SaveRefusedException>(() => _data.LoadCareer("career-1", TestParts.Registry()));
        Assert.Equal(RejectionKeys.SaveNewer, refused.MessageKey);
        Assert.Equal(EventArgument.Raw("file", "career.json"), Assert.Single(refused.Arguments));

        var overwrite = Assert.Throws<SaveRefusedException>(() => _data.SaveCareer("career-1", new Career(), TestParts.Registry(), Noon));
        Assert.Equal(RejectionKeys.SaveNewer, overwrite.MessageKey);
        Assert.Equal(newer, File.ReadAllText(path));
        Assert.False(File.Exists(path + ".tmp"));
    }

    [Fact]
    public void A_migration_rewrites_an_old_file_on_its_json_before_it_is_read()
    {
        // Version 1 of this test's schema called the money "cash"; version 2 calls it "money".
        var migrated = new List<int>();
        var schema = new SaveSchema([file =>
        {
            migrated.Add((int)file["schemaVersion"]!);
            var cash = file["cash"]!.DeepClone();
            file.Remove("cash");
            file["money"] = cash;
            return file;
        }]);
        var data = new DataFolder(_folder.Path, SaveSchemas.Current with { Career = schema });
        _folder.Write("saves/career-1/career.json", """
            { "schemaVersion": 1, "mode": "career", "savedAt": "2026-12-14T12:00:00+00:00", "cash": 4321 }
            """);

        var career = data.LoadCareer("career-1", TestParts.Registry());

        Assert.Equal([1], migrated);
        Assert.Equal(new Money(4321), career.Money);
        Assert.Equal(2, schema.Version);
        data.SaveCareer("career-1", career, TestParts.Registry(), Noon);
        Assert.Equal(2, VersionedFile.VersionOf(data.CareerFile("career-1")));
    }

    [Fact]
    public void A_career_of_version_1_gives_each_copy_of_equipment_the_grade_the_career_owned()
    {
        // Version 1: the inventory counted copies by part alone, and the career owned one grade of each piece of equipment.
        _folder.Write("saves/career-1/career.json", """
            {
              "schemaVersion": 1, "mode": "career", "savedAt": "2026-12-14T12:00:00+00:00", "money": 500,
              "inventory": { "test.knob": 2, "test.lever": 3, "test.wire": 7 },
              "unlockedTechs": [],
              "equipmentGrades": { "test.lever": "pro" }
            }
            """);

        var career = _data.LoadCareer("career-1", TestParts.Registry());

        // The copies of equipment take the grade the career owned; those of another part with grades, its first grade,
        // which they were placed at.
        Assert.Equal(
            [
                new KeyValuePair<PartAtGrade, int>(new(TestParts.Knob.Id, "cheap"), 2),
                new KeyValuePair<PartAtGrade, int>(new(TestParts.Lever.Id, "pro"), 3),
                new KeyValuePair<PartAtGrade, int>(new(TestParts.Wire.Id, null), 7),
            ],
            career.Inventory.Copies);
        Assert.Equal(new Money(500), career.Money);

        _data.SaveCareer("career-1", career, TestParts.Registry(), Noon);
        Assert.Equal(2, VersionedFile.VersionOf(_data.CareerFile("career-1")));
        Assert.Equal(career.Inventory.Copies, _data.LoadCareer("career-1", TestParts.Registry()).Inventory.Copies);
    }

    [Fact]
    public void A_file_whose_members_this_game_does_not_know_is_refused_as_unreadable()
    {
        _folder.Write("saves/career-1/career.json", """{ "schemaVersion": 1, "mode": "career", "gold": 3 }""");

        var refused = Assert.Throws<SaveRefusedException>(() => _data.LoadCareer("career-1", TestParts.Registry()));

        Assert.Equal(RejectionKeys.SaveUnreadable, refused.MessageKey);
    }

    // ---- Atomic writes. ----

    [Fact]
    public void An_interrupted_write_leaves_the_previous_file_readable()
    {
        var career = SomeCareer();
        _data.SaveCareer("career-1", career, TestParts.Registry(), Noon);
        var path = _data.CareerFile("career-1");
        var before = File.ReadAllText(path);

        // The game dies half way through writing the next save.
        Assert.Throws<IOException>(() => AtomicFile.Write(path, stream =>
        {
            stream.Write("{ \"schemaVersion\": 1, \"mo"u8);
            throw new IOException("The power went off.");
        }));

        Assert.Equal(before, File.ReadAllText(path));
        Assert.Equal(Describe(career), Describe(_data.LoadCareer("career-1", TestParts.Registry())));
    }

    [Fact]
    public void Each_write_keeps_the_previous_file_beside_it()
    {
        _data.SaveCareer("career-1", new Career(new Money(100)), TestParts.Registry(), Noon);
        _data.SaveCareer("career-1", new Career(new Money(200)), TestParts.Registry(), Noon);

        var path = _data.CareerFile("career-1");
        Assert.Contains("\"money\": 200", File.ReadAllText(path));
        Assert.Contains("\"money\": 100", File.ReadAllText(path + ".bak"));
        Assert.False(File.Exists(path + ".tmp"));
    }

    [Fact]
    public void A_file_lost_or_cut_short_is_read_from_the_previous_one()
    {
        _data.SaveCareer("career-1", new Career(new Money(100)), TestParts.Registry(), Noon);
        _data.SaveCareer("career-1", new Career(new Money(200)), TestParts.Registry(), Noon);
        var path = _data.CareerFile("career-1");

        File.WriteAllText(path, "{ \"schemaVersion\": 1, \"mo");
        Assert.Equal(new Money(100), _data.LoadCareer("career-1", TestParts.Registry()).Money);

        File.Delete(path);
        Assert.Equal(new Money(100), _data.LoadCareer("career-1", TestParts.Registry()).Money);
    }

    // ---- Parts the game no longer knows. ----

    [Fact]
    public void A_placed_part_no_mod_provides_any_more_refuses_the_career()
    {
        _data.SaveCareer("career-1", SomeCareer(), TestParts.Registry(), Noon);
        var registry = new PartRegistry();
        registry.Register(TestParts.Board);
        registry.Register(TestParts.Wire);
        registry.Register(TestParts.Knob);

        var refused = Assert.Throws<SaveRefusedException>(() => _data.LoadCareer("career-1", registry));

        Assert.Equal(RejectionKeys.SaveUnknownPart, refused.MessageKey);
        Assert.Equal(EventArgument.Raw("part", TestParts.High.Id), Assert.Single(refused.Arguments));
    }

    [Fact]
    public void A_placed_part_whose_shape_a_mod_changed_refuses_the_career()
    {
        _data.SaveCareer("career-1", SomeCareer(), TestParts.Registry(), Noon);
        var registry = TestParts.Registry();
        registry.Register(new PartData(
            TestParts.High.Id, TestParts.High.NameKey,
            [new(1, "OUT", PinKind.PushPull), new(2, "NC", PinKind.NotConnected), new(3, "NC", PinKind.NotConnected), new(4, "NC", PinKind.NotConnected)],
            new DipPackage(4, DipWidth.Narrow), new Money(100)));

        var refused = Assert.Throws<SaveRefusedException>(() => _data.LoadCareer("career-1", registry));

        Assert.Equal(RejectionKeys.SaveChangedPart, refused.MessageKey);
        Assert.Equal(EventArgument.Key("part", TestParts.High.NameKey), Assert.Single(refused.Arguments));
    }

    [Fact]
    public void A_cable_s_ends_make_the_round_trip_as_rows_of_plugs_with_their_Orientation()
    {
        var career = TestParts.Career();
        var build = career.MainWorkbench.Build;
        build.Add(new PlacedPart(1, TestParts.Board.Id, null, default, []));
        build.Add(new PlacedPart(2, TestParts.Noise.Id, null, new WorkbenchPoint(2000, 0), []));
        var from = new WireEnd([CircuitPoint.AtHole(1, "a1"), CircuitPoint.AtHole(1, "b1"), CircuitPoint.AtHole(1, "c1")], Orientation.Quarter);
        var to = new WireEnd([CircuitPoint.AtPin(2, 3), CircuitPoint.AtPin(2, 2), CircuitPoint.AtPin(2, 1)], Orientation.Half);
        build.Add(new PlacedWire(3, TestParts.Cable.Id, null, from, to, [new(50, 60)]));
        build.Add(new PlacedWire(4, TestParts.Wire.Id, null, CircuitPoint.AtHole(1, "a4"), CircuitPoint.AtPin(2, 8), []));

        _data.SaveCareer("career-1", career, TestParts.Registry(), Noon);
        var loaded = _data.LoadCareer("career-1", TestParts.Registry()).MainWorkbench.Build;

        var cable = Assert.Single(loaded.Wires, wire => wire.Id == 3);
        Assert.Equal(from, cable.From);
        Assert.Equal(to, cable.To);
        Assert.Equal(3, cable.Conductors);
        Assert.Equal(CircuitPoint.AtHole(1, "a4"), Assert.Single(loaded.Wires, wire => wire.Id == 4).From.First);
        Assert.Equal(CircuitPoint.AtHole(1, "b1"), loaded.TryGetWire(3, out var wire) ? wire.From.Plugs[1] : default);
        Assert.Equal(3, loaded.Occupant(1, "c1"));
    }

    [Fact]
    public void A_saved_end_with_a_number_of_plugs_other_than_the_cable_s_conductors_refuses_the_career()
    {
        var career = TestParts.Career();
        var build = career.MainWorkbench.Build;
        build.Add(new PlacedPart(1, TestParts.Board.Id, null, default, []));
        build.Add(new PlacedWire(3, TestParts.Cable.Id, null, new WireEnd([CircuitPoint.AtHole(1, "a1")]), new WireEnd([CircuitPoint.AtHole(1, "b1")]), []));
        _data.SaveCareer("career-1", career, TestParts.Registry(), Noon);

        var refused = Assert.Throws<SaveRefusedException>(() => _data.LoadCareer("career-1", TestParts.Registry()));

        Assert.Equal(RejectionKeys.SaveUnreadable, refused.MessageKey);
    }

    [Theory]
    [InlineData(9, "a1")]
    [InlineData(1, "z9")]
    public void A_pin_planted_in_a_hole_the_build_does_not_have_refuses_the_career(int holder, string hole)
    {
        var career = TestParts.Career();
        var build = career.MainWorkbench.Build;
        build.Add(new PlacedPart(1, TestParts.Board.Id, null, default, []));
        build.Add(new PlacedPart(2, TestParts.High.Id, null, default, [new(1, holder, hole)]));
        _data.SaveCareer("career-1", career, TestParts.Registry(), Noon);

        var refused = Assert.Throws<SaveRefusedException>(() => _data.LoadCareer("career-1", TestParts.Registry()));

        Assert.Equal(RejectionKeys.SaveUnreadable, refused.MessageKey);
    }

    [Fact]
    public void A_part_with_more_conductors_has_another_shape_and_a_wire_keeps_its_fingerprint()
    {
        var cable = new PartData("test.cable", "test.part.cable", [], new WirePackage(8), new Money(30));

        Assert.NotEqual(ShapeFingerprint.Of(TestParts.Cable), ShapeFingerprint.Of(cable));
        var wire = new PartData("test.wire", "test.part.wire", [], new WirePackage(), new Money(10));
        Assert.Equal(ShapeFingerprint.Of(new PartData("test.wire", "test.part.wire", [], new WirePackage(1), new Money(10))), ShapeFingerprint.Of(wire));
    }

    [Fact]
    public void A_part_s_price_or_name_may_change_without_changing_its_shape()
    {
        var renamed = new PartData(TestParts.High.Id, "test.part.renamed", TestParts.High.Pins, TestParts.High.Package, new Money(999));

        Assert.Equal(ShapeFingerprint.Of(TestParts.High), ShapeFingerprint.Of(renamed));
        Assert.NotEqual(ShapeFingerprint.Of(TestParts.High), ShapeFingerprint.Of(TestParts.Low));
        Assert.NotEqual(ShapeFingerprint.Of(TestParts.Board), ShapeFingerprint.Of(TestParts.Wire));
    }

    [Fact]
    public void A_chip_s_bytes_make_the_round_trip_and_an_erased_chip_saves_none()
    {
        var career = TestParts.Career();
        var build = career.MainWorkbench.Build;
        build.Add(new PlacedPart(1, TestParts.Memory.Id, null, default, []));
        build.Add(new PlacedPart(2, TestParts.Memory.Id, null, new WorkbenchPoint(500, 0), []));
        build.SetContent(1, [0xEA, 0x00, 0x80, 0x42]);

        _data.SaveCareer("career-1", career, TestParts.Registry(), Noon);
        var loaded = _data.LoadCareer("career-1", TestParts.Registry()).MainWorkbench.Build;

        Assert.Equal([0xEA, 0x00, 0x80, 0x42], loaded.Content(1).ToArray());
        Assert.True(loaded.Content(2).IsEmpty);
        var parts = JsonNode.Parse(File.ReadAllText(_data.WorkbenchFile("career-1", "main")))!["parts"]!.AsArray();
        Assert.Equal("6gCAQg==", (string)parts[0]!["content"]!);
        Assert.False(parts[1]!.AsObject().ContainsKey("content"));
    }

    [Theory]
    [InlineData("6gCA")]
    [InlineData("not base 64")]
    public void Saved_bytes_that_do_not_fit_the_chip_refuse_the_career_as_unreadable(string content)
    {
        var career = TestParts.Career();
        career.MainWorkbench.Build.Add(new PlacedPart(1, TestParts.Memory.Id, null, default, []));
        _data.SaveCareer("career-1", career, TestParts.Registry(), Noon);
        var path = _data.WorkbenchFile("career-1", "main");
        var workbench = JsonNode.Parse(File.ReadAllText(path))!;
        workbench["parts"]![0]!["content"] = content;
        File.WriteAllText(path, workbench.ToJsonString());
        File.Delete(path + ".bak");

        var refused = Assert.Throws<SaveRefusedException>(() => _data.LoadCareer("career-1", TestParts.Registry()));

        Assert.Equal(RejectionKeys.SaveUnreadable, refused.MessageKey);
    }

    [Fact]
    public void The_size_of_a_chip_s_content_is_part_of_its_shape()
    {
        var bigger = new PartData(TestParts.Memory.Id, TestParts.Memory.NameKey, TestParts.Memory.Pins, TestParts.Memory.Package,
            TestParts.Memory.Price, content: new ContentData(8));

        Assert.NotEqual(ShapeFingerprint.Of(TestParts.Memory), ShapeFingerprint.Of(bigger));
        Assert.NotEqual(ShapeFingerprint.Of(TestParts.High), ShapeFingerprint.Of(TestParts.Memory));
    }

    // ---- The list of careers. ----

    [Fact]
    public void Careers_are_listed_the_most_recently_saved_first_those_this_game_cannot_open_last()
    {
        Assert.Empty(_data.ListCareers());
        Assert.Equal("career-1", _data.NewCareerId());

        _data.SaveCareer("career-1", new Career(), TestParts.Registry(), Noon);
        _data.SaveCareer("career-2", new Career(), TestParts.Registry(), Noon.AddMinutes(5));
        _data.SaveCareer("career-3", new Career(), TestParts.Registry(), Noon.AddMinutes(1));
        _folder.Write("saves/career-9/career.json", """{ "schemaVersion": 7 }""");
        _folder.Write("saves/career-4/career.json", "not json");
        Directory.CreateDirectory(Path.Combine(_data.SavesFolder, "stray"));

        var careers = _data.ListCareers();
        Assert.Equal(
            [("career-2", SavedCareerStatus.Ready), ("career-3", SavedCareerStatus.Ready), ("career-1", SavedCareerStatus.Ready)],
            careers.Take(3).Select(career => (career.Id, career.Status)));
        Assert.Equal(
            [("career-4", SavedCareerStatus.Unreadable), ("career-9", SavedCareerStatus.Newer)],
            careers.Skip(3).Select(career => (career.Id, career.Status)).OrderBy(career => career.Id));
        Assert.Equal(Noon.AddMinutes(5), _data.ListCareers()[0].SavedAt);
        Assert.Equal("career-10", _data.NewCareerId());
    }

    [Fact]
    public void A_career_that_is_not_there_is_refused()
    {
        var refused = Assert.Throws<SaveRefusedException>(() => _data.LoadCareer("career-5", TestParts.Registry()));

        Assert.Equal(RejectionKeys.NoSuchCareer, refused.MessageKey);
    }

    // ---- Settings. ----

    [Fact]
    public void Settings_default_to_english_and_two_minutes_and_make_the_round_trip()
    {
        Assert.Equal(GameSettings.Default, _data.LoadSettings());
        Assert.Equal(TimeSpan.FromMinutes(2), GameSettings.Default.SaveInterval);

        Assert.True(_data.SaveSettings(new GameSettings("fr", 7)));

        Assert.Equal(new GameSettings("fr", 7), _data.LoadSettings());
        Assert.Equal(1, VersionedFile.VersionOf(_data.SettingsFile));
        Assert.Equal(Path.Combine(_folder.Path, "settings.json"), _data.SettingsFile);
    }

    [Fact]
    public void The_save_interval_is_kept_between_one_and_ten_minutes()
    {
        _folder.Write("settings.json", """{ "schemaVersion": 1, "language": "en", "saveIntervalMinutes": 60 }""");

        Assert.Equal(10, _data.LoadSettings().SaveIntervalMinutes);
        Assert.Equal(TimeSpan.FromMinutes(1), new GameSettings("en", 0).SaveInterval);
    }

    [Fact]
    public void Newer_settings_are_not_read_and_never_written_over()
    {
        var newer = _folder.Write("settings.json", """{ "schemaVersion": 2, "language": "fr", "colour": "green" }""");

        Assert.Equal(GameSettings.Default, _data.LoadSettings());
        Assert.False(_data.SaveSettings(new GameSettings("en", 3)));
        Assert.Equal("""{ "schemaVersion": 2, "language": "fr", "colour": "green" }""", File.ReadAllText(newer));
    }

    [Fact]
    public void Panel_zooms_make_the_round_trip_with_the_panels_this_game_does_not_know()
    {
        var zooms = new Dictionary<string, int> { ["core.inventory"] = 150, ["mod.missing-panel"] = 70 };

        Assert.True(_data.SaveSettings(new GameSettings("fr", 7, zooms)));

        var loaded = _data.LoadSettings();
        Assert.Equal(zooms, loaded.PanelZooms);
        Assert.Equal(new GameSettings("fr", 7, zooms), loaded);
        Assert.Empty(GameSettings.Default.PanelZooms);
    }

    [Fact]
    public void Panel_zooms_out_of_range_are_clamped_and_unknown_ids_kept()
    {
        _folder.Write("settings.json", """{ "schemaVersion": 1, "panelZooms": { "a": 5, "b": 900, "c": 120, "mod.gone": 80 } }""");

        var zooms = _data.LoadSettings().PanelZooms;

        Assert.Equal(50, zooms["a"]);
        Assert.Equal(200, zooms["b"]);
        Assert.Equal(120, zooms["c"]);
        Assert.Equal(80, zooms["mod.gone"]);
    }

    [Fact]
    public void The_career_file_holds_no_zoom()
    {
        _data.SaveSettings(new GameSettings("en", 2, new Dictionary<string, int> { ["core.inventory"] = 150 }));
        Assert.DoesNotContain("zoom", File.ReadAllText(_data.SettingsFile).Replace("panelZooms", ""), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("panelZooms", File.ReadAllText(_data.SettingsFile));
        foreach (var career in Directory.EnumerateFiles(_folder.Path, "career.json", SearchOption.AllDirectories))
            Assert.DoesNotContain("zoom", File.ReadAllText(career), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void The_palette_makes_the_round_trip_and_is_atelier_when_absent()
    {
        Assert.Equal(GameSettings.DefaultPalette, _data.LoadSettings().Palette);
        Assert.Equal("atelier", GameSettings.DefaultPalette);

        _folder.Write("settings.json", """{ "schemaVersion": 1, "language": "fr" }""");
        Assert.Equal("atelier", _data.LoadSettings().Palette);

        Assert.True(_data.SaveSettings(GameSettings.Default with { Palette = "c64" }));
        Assert.Equal("c64", _data.LoadSettings().Palette);
        Assert.Contains("\"palette\": \"c64\"", File.ReadAllText(_data.SettingsFile));
        Assert.NotEqual(GameSettings.Default, GameSettings.Default with { Palette = "amber" });
    }

    [Fact]
    public void A_blank_palette_in_the_settings_is_atelier_and_an_unknown_one_is_kept_for_the_presentation_to_resolve()
    {
        _folder.Write("settings.json", """{ "schemaVersion": 1, "palette": "  " }""");
        Assert.Equal("atelier", _data.LoadSettings().Palette);

        _folder.Write("settings.json", """{ "schemaVersion": 1, "palette": "mod.green" }""");
        Assert.Equal("mod.green", _data.LoadSettings().Palette);
    }

    [Fact]
    public void The_career_file_holds_no_palette()
    {
        _data.SaveSettings(GameSettings.Default with { Palette = "amber" });
        foreach (var career in Directory.EnumerateFiles(_folder.Path, "career.json", SearchOption.AllDirectories))
            Assert.DoesNotContain("palette", File.ReadAllText(career), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void The_display_makes_the_round_trip_and_is_the_window_when_absent_or_blank()
    {
        Assert.Equal("window", GameSettings.DefaultDisplay);
        Assert.Equal("window", _data.LoadSettings().Display);

        _folder.Write("settings.json", """{ "schemaVersion": 1, "display": "  " }""");
        Assert.Equal("window", _data.LoadSettings().Display);

        Assert.True(_data.SaveSettings(GameSettings.Default with { Display = "fullscreen" }));
        Assert.Equal("fullscreen", _data.LoadSettings().Display);
        Assert.Contains("\"display\": \"fullscreen\"", File.ReadAllText(_data.SettingsFile));
        Assert.NotEqual(GameSettings.Default, GameSettings.Default with { Display = "fullscreen" });
    }

    [Fact]
    public void An_unknown_display_is_kept_for_the_presentation_to_resolve_and_the_career_file_holds_none()
    {
        _folder.Write("settings.json", """{ "schemaVersion": 1, "display": "mod.wide" }""");
        Assert.Equal("mod.wide", _data.LoadSettings().Display);

        _data.SaveSettings(GameSettings.Default with { Display = "fullscreen" });
        foreach (var career in Directory.EnumerateFiles(_folder.Path, "career.json", SearchOption.AllDirectories))
            Assert.DoesNotContain("display", File.ReadAllText(career), StringComparison.OrdinalIgnoreCase);
    }
}
